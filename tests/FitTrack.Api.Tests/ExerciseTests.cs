using System.Net;
using System.Net.Http.Headers;
using FitTrack.Api.Constants;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace FitTrack.Api.Tests;

public sealed class ExerciseTests : IDisposable
{
    private const int SmallLimitBytes = 1024;

    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] WebpBytes = [.. "RIFF"u8, 0, 0, 0, 0, .. "WEBP"u8, 0, 0, 0, 0];
    private static readonly byte[] ExeBytes = [.. "MZ"u8, 0x90, 0, 3, 0, 0, 0, 4, 0, 0, 0, 0xFF, 0xFF];

    private readonly string _uploads = Path.Combine(Path.GetTempPath(), $"fittrack-exercises-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_uploads))
        {
            Directory.Delete(_uploads, recursive: true);
        }
    }

    private sealed record Session(TestApp App, string Admin, string Client, string Trainer, int ClientId, int TrainerId, int MuscleGroupId, int EquipmentTypeId)
        : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private async Task<Session> StartAsync(Action<IServiceCollection>? configureServices = null)
    {
        var configuration = TestConfiguration.Valid();
        configuration["UPLOADS_PATH"] = _uploads;
        configuration["UPLOAD_MAX_SIZE_BYTES"] = SmallLimitBytes.ToString();

        var app = await TestApp.StartAsync(configuration: configuration, configureServices: configureServices);
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));

        var client = await app.RegisterAsync("client1");
        var trainer = await app.RegisterAsync("trainer1", "trainer");
        await app.RegisterAsync("boss");
        await app.WithDbAsync(async context =>
        {
            var admin = await context.Roles.SingleAsync(role => role.Name == AppRoles.Admin);
            (await context.Users.SingleAsync(user => user.Username == "boss")).RoleId = admin.Id;
            await context.SaveChangesAsync();
        });

        using var login = await app.LoginAsync("boss", AuthTestHost.NewPassword);
        var adminToken = (await login.ReadJsonAsync()).GetProperty("token").GetString()!;

        var muscleGroupId = 0;
        var equipmentTypeId = 0;
        await app.WithDbAsync(async context =>
        {
            var muscle = new MuscleGroup { Name = "Grudi" };
            var equipment = new EquipmentType { Name = "Šipka" };
            context.AddRange(muscle, equipment);
            await context.SaveChangesAsync();
            muscleGroupId = muscle.Id;
            equipmentTypeId = equipment.Id;
        });

        return new Session(
            app, adminToken, client, trainer, await app.UserIdAsync("client1"), await app.UserIdAsync("trainer1"), muscleGroupId, equipmentTypeId);
    }

    private static object Body(Session session, string name = "Potisak", string? description = null, int? muscleGroupId = null) => new
    {
        name,
        muscleGroupId = muscleGroupId ?? session.MuscleGroupId,
        equipmentTypeId = session.EquipmentTypeId,
        description,
    };

    private static async Task<int> CreateAsync(Session session, string name = "Potisak")
    {
        using var response = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Exercises, session.Admin, Body(session, name));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("id").GetInt32();
    }

    private static async Task<int> AddCustomAsync(Session session, int ownerId, string name = "Moja vježba", bool isDeleted = false)
    {
        var id = 0;
        await session.App.WithDbAsync(async context =>
        {
            var exercise = new Exercise
            {
                Name = name,
                MuscleGroupId = session.MuscleGroupId,
                EquipmentTypeId = session.EquipmentTypeId,
                IsCustom = true,
                CreatedById = ownerId,
                IsDeleted = isDeleted,
            };
            context.Exercises.Add(exercise);
            await context.SaveChangesAsync();
            id = exercise.Id;
        });
        return id;
    }

    private static async Task<HttpResponseMessage> UploadAsync(
        Session session,
        string? token,
        int id,
        byte[]? content,
        string contentType = ImageConstants.Png,
        string fileName = "slika.png")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{ApiRoutes.Exercises}/{id}/image");
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        var form = new MultipartFormDataContent { { new StringContent("x"), "note" } };
        if (content is not null)
        {
            var file = new ByteArrayContent(content);
            file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            form.Add(file, "file", fileName);
        }

        request.Content = form;
        return await session.App.Client.SendAsync(request);
    }

    private static async Task<string?> ImagePathAsync(Session session, int id)
    {
        string? path = null;
        await session.App.WithDbAsync(async context =>
            path = await context.Exercises.Where(exercise => exercise.Id == id).Select(exercise => exercise.ImagePath).SingleAsync());
        return path;
    }

    private static string FieldError(System.Text.Json.JsonElement json, string field) =>
        json.GetProperty("errors").GetProperty(field)[0].GetString()!;

    [Fact]
    public async Task Admin_creates_a_catalog_exercise_and_a_client_cannot()
    {
        await using var session = await StartAsync();

        using var created = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Exercises, session.Admin, Body(session, "  Potisak  ", "Opis"));
        var json = await created.ReadJsonAsync();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("Potisak", json.GetProperty("name").GetString());
        Assert.Equal("Grudi", json.GetProperty("muscleGroupName").GetString());
        Assert.False(json.GetProperty("isCustom").GetBoolean());
        Assert.True(json.GetProperty("canEdit").GetBoolean());

        using var forbidden = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Exercises, session.Client, Body(session, "Drugo"));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var anonymous = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Exercises, null, Body(session, "Drugo"));
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task Invalid_input_is_rejected_with_a_message_per_field()
    {
        await using var session = await StartAsync();

        using var response = await session.App.SendAsync(
            HttpMethod.Post, ApiRoutes.Exercises, session.Admin, new { name = "A", muscleGroupId = 0, equipmentTypeId = 0 });
        var json = await response.ReadJsonAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ExerciseMessages.NameLength, FieldError(json, "name"));
        Assert.Equal(ExerciseMessages.MuscleGroupRequired, FieldError(json, "muscleGroupId"));
        Assert.Equal(ExerciseMessages.EquipmentTypeRequired, FieldError(json, "equipmentTypeId"));

        using var unknown = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Exercises, session.Admin, Body(session, "Potisak", null, 9999));
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal(ExerciseMessages.MuscleGroupMissing, FieldError(await unknown.ReadJsonAsync(), "muscleGroupId"));

        using var longDescription = await session.App.SendAsync(
            HttpMethod.Post, ApiRoutes.Exercises, session.Admin, Body(session, "Potisak", new string('x', FieldLengths.Description + 1)));
        Assert.Equal(HttpStatusCode.BadRequest, longDescription.StatusCode);
    }

    [Fact]
    public async Task Catalog_names_are_unique_ignoring_case_and_a_deleted_name_is_free_again()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session, "Potisak");
        var other = await CreateAsync(session, "Zgib");

        using var duplicate = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Exercises, session.Admin, Body(session, "  POTISAK "));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(ExerciseMessages.DuplicateName, FieldError(await duplicate.ReadJsonAsync(), "name"));

        using var renameToTaken = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Exercises}/{other}", session.Admin, Body(session, "potisak"));
        Assert.Equal(HttpStatusCode.Conflict, renameToTaken.StatusCode);

        using var sameName = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Exercises}/{id}", session.Admin, Body(session, "Potisak", "Novi opis"));
        Assert.Equal(HttpStatusCode.OK, sameName.StatusCode);

        using var deleted = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.Exercises}/{id}", session.Admin);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var again = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.Exercises, session.Admin, Body(session, "Potisak"));
        Assert.Equal(HttpStatusCode.Created, again.StatusCode);
    }

    [Fact]
    public async Task A_user_sees_the_catalog_and_own_custom_exercises_only()
    {
        await using var session = await StartAsync();
        var catalog = await CreateAsync(session, "Katalog");
        var mine = await AddCustomAsync(session, session.ClientId, "Moja");
        var theirs = await AddCustomAsync(session, session.TrainerId, "Tuđa");
        var deleted = await AddCustomAsync(session, session.ClientId, "Obrisana", isDeleted: true);

        using var list = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.Exercises, session.Client);
        var ids = (await list.ReadJsonAsync()).GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetInt32()).ToList();

        Assert.Equal(new[] { mine, catalog }, ids);

        using var foreign = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Exercises}/{theirs}", session.Client);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        using var gone = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Exercises}/{deleted}", session.Client);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);

        using var adminList = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.Exercises, session.Admin);
        var adminIds = (await adminList.ReadJsonAsync()).GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetInt32());
        Assert.Equal(new[] { catalog }, adminIds);
    }

    [Fact]
    public async Task List_filters_by_name_muscle_group_and_equipment()
    {
        await using var session = await StartAsync();
        var otherMuscle = 0;
        var otherEquipment = 0;
        await session.App.WithDbAsync(async context =>
        {
            var muscle = new MuscleGroup { Name = "Leđa" };
            var equipment = new EquipmentType { Name = "Sajla" };
            context.AddRange(muscle, equipment);
            await context.SaveChangesAsync();
            otherMuscle = muscle.Id;
            otherEquipment = equipment.Id;
        });

        await CreateAsync(session, "Potisak sa šipkom");
        using var row = await session.App.SendAsync(
            HttpMethod.Post, ApiRoutes.Exercises, session.Admin,
            new { name = "Veslanje", muscleGroupId = otherMuscle, equipmentTypeId = otherEquipment });
        Assert.Equal(HttpStatusCode.Created, row.StatusCode);

        async Task<List<string>> NamesAsync(string query)
        {
            using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Exercises}?{query}", session.Client);
            return (await response.ReadJsonAsync()).GetProperty("items").EnumerateArray().Select(item => item.GetProperty("name").GetString()!).ToList();
        }

        Assert.Equal(["Potisak sa šipkom"], await NamesAsync("search=Potisak"));
        Assert.Equal(["Veslanje"], await NamesAsync($"muscleGroupId={otherMuscle}"));
        Assert.Equal(["Potisak sa šipkom"], await NamesAsync($"equipmentTypeId={session.EquipmentTypeId}"));
        Assert.Empty(await NamesAsync($"search=veslanje&muscleGroupId={session.MuscleGroupId}"));
    }

    [Fact]
    public async Task Page_size_is_capped()
    {
        await using var session = await StartAsync();
        await CreateAsync(session);

        using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Exercises}?pageSize=1000", session.Client);

        Assert.Equal(PagingConstants.MaxPageSize, (await response.ReadJsonAsync()).GetProperty("pageSize").GetInt32());
    }

    [Fact]
    public async Task Only_the_owner_changes_a_custom_exercise_and_only_the_admin_changes_the_catalog()
    {
        await using var session = await StartAsync();
        var catalog = await CreateAsync(session, "Katalog");
        var mine = await AddCustomAsync(session, session.ClientId, "Moja");
        var theirs = await AddCustomAsync(session, session.TrainerId, "Tuđa");

        using var ownEdit = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Exercises}/{mine}", session.Client, Body(session, "Moja nova"));
        Assert.Equal(HttpStatusCode.OK, ownEdit.StatusCode);
        Assert.True((await ownEdit.ReadJsonAsync()).GetProperty("canEdit").GetBoolean());

        using var catalogEdit = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Exercises}/{catalog}", session.Client, Body(session, "Hak"));
        Assert.Equal(HttpStatusCode.Forbidden, catalogEdit.StatusCode);

        using var foreignEdit = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Exercises}/{theirs}", session.Client, Body(session, "Hak"));
        Assert.Equal(HttpStatusCode.NotFound, foreignEdit.StatusCode);

        using var foreignDelete = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.Exercises}/{theirs}", session.Client);
        Assert.Equal(HttpStatusCode.NotFound, foreignDelete.StatusCode);

        using var catalogDelete = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.Exercises}/{catalog}", session.Client);
        Assert.Equal(HttpStatusCode.Forbidden, catalogDelete.StatusCode);

        using var ownDelete = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.Exercises}/{mine}", session.Client);
        Assert.Equal(HttpStatusCode.NoContent, ownDelete.StatusCode);
    }

    [Fact]
    public async Task Delete_is_blocked_while_a_plan_uses_the_exercise_and_is_soft_afterwards()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session);
        var splitId = 0;
        var planId = 0;
        await session.App.WithDbAsync(async context =>
        {
            var split = new SplitType { Name = "Bro split" };
            context.SplitTypes.Add(split);
            await context.SaveChangesAsync();
            splitId = split.Id;

            var plan = new Plan
            {
                Name = "Plan", TrainerId = session.TrainerId, SplitTypeId = split.Id, DurationWeeks = 4, Price = 10,
                Workouts = [new PlanWorkout { Name = "A", Exercises = [new PlanExercise { ExerciseId = id }] }],
            };
            context.Plans.Add(plan);
            await context.SaveChangesAsync();
            planId = plan.Id;
        });

        using var blocked = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.Exercises}/{id}", session.Admin);
        Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
        Assert.Contains("(broj planova: 1)", (await blocked.ReadJsonAsync()).GetProperty("detail").GetString());

        using var read = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Exercises}/{id}", session.Admin);
        Assert.Equal(1, (await read.ReadJsonAsync()).GetProperty("planUsageCount").GetInt32());

        await session.App.WithDbAsync(async context =>
        {
            (await context.Plans.SingleAsync(plan => plan.Id == planId)).IsDeleted = true;
            await context.SaveChangesAsync();
        });

        using var deleted = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.Exercises}/{id}", session.Admin);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var gone = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Exercises}/{id}", session.Admin);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        await session.App.WithDbAsync(async context => Assert.True(await context.Exercises.AnyAsync(exercise => exercise.Id == id && exercise.IsDeleted)));
        Assert.True(splitId > 0);
    }

    [Theory]
    [InlineData(ImageConstants.Png, ".png")]
    [InlineData(ImageConstants.Jpeg, ".jpg")]
    [InlineData(ImageConstants.Webp, ".webp")]
    public async Task A_real_image_is_stored_and_served_with_its_detected_type(string contentType, string extension)
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session);
        var bytes = contentType switch { ImageConstants.Png => PngBytes, ImageConstants.Jpeg => JpegBytes, _ => WebpBytes };

        using var upload = await UploadAsync(session, session.Admin, id, bytes, contentType, $"x{extension}");
        var json = await upload.ReadJsonAsync();
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
        Assert.StartsWith($"/exercises/{id}/image?v=", json.GetProperty("imageUrl").GetString());
        Assert.EndsWith(extension, await ImagePathAsync(session, id));

        using var download = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Exercises}/{id}/image", session.Client);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(contentType, download.Content.Headers.ContentType?.MediaType);
        Assert.Equal("nosniff", download.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(bytes, await download.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task A_renamed_executable_is_rejected_even_with_an_image_type_and_name()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session);

        using var response = await UploadAsync(session, session.Admin, id, ExeBytes, ImageConstants.Png, "virus.png");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ImageMessages.WrongContent, FieldError(await response.ReadJsonAsync(), "file"));
        Assert.Null(await ImagePathAsync(session, id));
        Assert.False(Directory.Exists(Path.Combine(_uploads, ImageConstants.ExercisesFolder)));
    }

    [Fact]
    public async Task A_mismatched_or_unsupported_type_is_rejected()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session);

        using var mismatch = await UploadAsync(session, session.Admin, id, JpegBytes, ImageConstants.Png);
        Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);

        using var svg = await UploadAsync(session, session.Admin, id, "<svg/>"u8.ToArray(), "image/svg+xml", "x.svg");
        Assert.Equal(ImageMessages.WrongType, FieldError(await svg.ReadJsonAsync(), "file"));

        using var fakeWebp = await UploadAsync(session, session.Admin, id, [.. "RIFF"u8, 0, 0, 0, 0, .. "WAVE"u8], ImageConstants.Webp, "x.webp");
        Assert.Equal(HttpStatusCode.BadRequest, fakeWebp.StatusCode);

        using var missing = await UploadAsync(session, session.Admin, id, null);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(ImageMessages.Required, FieldError(await missing.ReadJsonAsync(), "file"));

        using var empty = await UploadAsync(session, session.Admin, id, []);
        Assert.Equal(ImageMessages.Empty, FieldError(await empty.ReadJsonAsync(), "file"));
    }

    [Fact]
    public async Task An_oversize_image_is_rejected_by_its_declared_and_by_its_real_size()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session);

        // Slightly above the limit: the file check answers with the limit in the message.
        using var above = await UploadAsync(session, session.Admin, id, [.. PngBytes, .. new byte[SmallLimitBytes]]);
        Assert.Equal(HttpStatusCode.BadRequest, above.StatusCode);
        Assert.Contains("najviše", FieldError(await above.ReadJsonAsync(), "file"));

        // Far above the limit: the request is refused before the form is read.
        using var far = await UploadAsync(session, session.Admin, id, [.. PngBytes, .. new byte[SmallLimitBytes + ImageConstants.MultipartOverheadBytes + 1]]);
        Assert.Equal(HttpStatusCode.BadRequest, far.StatusCode);
        Assert.Contains("najviše", (await far.ReadJsonAsync()).GetProperty("detail").GetString());
        Assert.Null(await ImagePathAsync(session, id));
    }

    [Fact]
    public async Task Upload_needs_a_token_and_ownership()
    {
        await using var session = await StartAsync();
        var catalog = await CreateAsync(session);
        var mine = await AddCustomAsync(session, session.ClientId);
        var theirs = await AddCustomAsync(session, session.TrainerId, "Tuđa");

        using var anonymous = await UploadAsync(session, null, catalog, PngBytes);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using var catalogUpload = await UploadAsync(session, session.Client, catalog, PngBytes);
        Assert.Equal(HttpStatusCode.Forbidden, catalogUpload.StatusCode);

        using var foreign = await UploadAsync(session, session.Client, theirs, PngBytes);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        using var own = await UploadAsync(session, session.Client, mine, PngBytes);
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
    }

    [Fact]
    public async Task Replacing_an_image_removes_the_uploaded_file_but_never_a_seed_file()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session);
        var seedFile = Path.Combine(_uploads, ImageConstants.ExercisesFolder, "seed-image.png");
        Directory.CreateDirectory(Path.GetDirectoryName(seedFile)!);
        await File.WriteAllBytesAsync(seedFile, PngBytes);
        await session.App.WithDbAsync(async context =>
        {
            (await context.Exercises.SingleAsync(exercise => exercise.Id == id)).ImagePath = "exercises/seed-image.png";
            await context.SaveChangesAsync();
        });

        using var first = await UploadAsync(session, session.Admin, id, PngBytes);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.True(File.Exists(seedFile));
        var firstPath = Path.Combine(_uploads, (await ImagePathAsync(session, id))!);
        Assert.True(File.Exists(firstPath));

        using var second = await UploadAsync(session, session.Admin, id, JpegBytes, ImageConstants.Jpeg, "b.jpg");
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.False(File.Exists(firstPath));
        Assert.True(File.Exists(Path.Combine(_uploads, (await ImagePathAsync(session, id))!)));
    }

    [Fact]
    public async Task Download_is_authorized_and_stays_inside_the_uploads_folder()
    {
        await using var session = await StartAsync();
        var catalog = await CreateAsync(session);
        var theirs = await AddCustomAsync(session, session.TrainerId, "Tuđa");
        await File.WriteAllBytesAsync(Path.Combine(Path.GetTempPath(), "outside.png"), PngBytes);
        await session.App.WithDbAsync(async context =>
        {
            (await context.Exercises.SingleAsync(exercise => exercise.Id == theirs)).ImagePath = "x.png";
            (await context.Exercises.SingleAsync(exercise => exercise.Id == catalog)).ImagePath = "../outside.png";
            await context.SaveChangesAsync();
        });
        using var own = await UploadAsync(session, session.Trainer, theirs, PngBytes);
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);

        using var anonymous = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Exercises}/{theirs}/image", null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        using var otherUser = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Exercises}/{theirs}/image", session.Client);
        Assert.Equal(HttpStatusCode.NotFound, otherUser.StatusCode);

        using var owner = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Exercises}/{theirs}/image", session.Trainer);
        Assert.Equal(HttpStatusCode.OK, owner.StatusCode);

        using var traversal = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Exercises}/{catalog}/image", session.Admin);
        Assert.Equal(HttpStatusCode.NotFound, traversal.StatusCode);
    }

    [Fact]
    public async Task An_exercise_without_an_image_has_no_url_and_no_download()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session);

        using var read = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Exercises}/{id}", session.Client);
        Assert.Equal(System.Text.Json.JsonValueKind.Null, (await read.ReadJsonAsync()).GetProperty("imageUrl").ValueKind);

        using var download = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Exercises}/{id}/image", session.Client);
        Assert.Equal(HttpStatusCode.NotFound, download.StatusCode);
    }

    [Fact]
    public void Seed_catalog_names_are_unique_ignoring_case()
    {
        var names = SeedCatalog.Exercises.Select(exercise => exercise.Name.ToLowerInvariant()).ToList();

        Assert.Equal(names.Count, names.Distinct().Count());
    }

    [Fact]
    public async Task A_failed_save_removes_the_image_that_was_just_written()
    {
        var failure = new FailingSaveInterceptor();
        await using var session = await StartAsync(services => services.AddDbContext<FitTrack.Api.Data.FitTrackDbContext>(options => options.AddInterceptors(failure)));
        var id = await CreateAsync(session);

        failure.Enabled = true;
        using var failed = await UploadAsync(session, session.Admin, id, PngBytes);
        failure.Enabled = false;

        Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
        Assert.Null(await ImagePathAsync(session, id));
        var folder = Path.Combine(_uploads, ImageConstants.ExercisesFolder);
        Assert.Empty(Directory.Exists(folder) ? Directory.GetFiles(folder) : []);

        using var retry = await UploadAsync(session, session.Admin, id, PngBytes);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Single(Directory.GetFiles(folder));
    }

    private sealed class FailingSaveInterceptor : SaveChangesInterceptor
    {
        public bool Enabled { get; set; }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            Enabled ? throw new DbUpdateException("Simulated failure.") : base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
