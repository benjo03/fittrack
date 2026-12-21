using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace FitTrack.Api.Tests;

public sealed class NewsTests : IDisposable
{
    private const int SmallLimitBytes = 1024;

    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] ExeBytes = [.. "MZ"u8, 0x90, 0, 3, 0, 0, 0, 4, 0, 0, 0, 0xFF, 0xFF];

    private readonly string _uploads = Path.Combine(Path.GetTempPath(), $"fittrack-news-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_uploads))
        {
            Directory.Delete(_uploads, recursive: true);
        }
    }

    private sealed record Session(TestApp App, string Admin, string Client, string Trainer) : IAsyncDisposable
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
        return new Session(app, adminToken, client, trainer);
    }

    private static object Body(string title = "Nova vijest", string content = "Tekst vijesti.", string? publishedAt = null) => new
    {
        title,
        content,
        publishedAt = publishedAt ?? DateTime.UtcNow.AddHours(-1).ToString("O"),
    };

    private static async Task<int> CreateAsync(Session session, string title = "Nova vijest", string? publishedAt = null, string content = "Tekst vijesti.")
    {
        using var response = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.News, session.Admin, Body(title, content, publishedAt));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("id").GetInt32();
    }

    private static string Future() => DateTime.UtcNow.AddDays(3).ToString("O");

    private static async Task<HttpResponseMessage> UploadAsync(
        Session session,
        string? token,
        int id,
        byte[]? content,
        string contentType = ImageConstants.Png,
        string fileName = "slika.png")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{ApiRoutes.News}/{id}/image");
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
            path = await context.News.Where(news => news.Id == id).Select(news => news.ImagePath).SingleAsync());
        return path;
    }

    private static async Task<DateTime> StoredPublishedAtAsync(Session session, int id)
    {
        var value = default(DateTime);
        await session.App.WithDbAsync(async context =>
            value = await context.News.Where(news => news.Id == id).Select(news => news.PublishedAt).SingleAsync());
        return value;
    }

    private static string FieldError(JsonElement json, string field) =>
        json.GetProperty("errors").GetProperty(field)[0].GetString()!;

    [Fact]
    public async Task Admin_creates_edits_and_deletes_and_the_item_carries_the_author()
    {
        await using var session = await StartAsync();

        using var created = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.News, session.Admin, Body("  Naslov  ", "  Tekst  "));
        var json = await created.ReadJsonAsync();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal("Naslov", json.GetProperty("title").GetString());
        Assert.Equal("Tekst", json.GetProperty("content").GetString());
        Assert.False(json.GetProperty("isScheduled").GetBoolean());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("imageUrl").ValueKind);
        Assert.False(string.IsNullOrWhiteSpace(json.GetProperty("authorName").GetString()));
        var id = json.GetProperty("id").GetInt32();

        using var updated = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.News}/{id}", session.Admin, Body("Izmijenjeno", "Novi tekst"));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal("Izmijenjeno", (await updated.ReadJsonAsync()).GetProperty("title").GetString());

        using var deleted = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.News}/{id}", session.Admin);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        using var gone = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.News}/{id}", session.Admin);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        Assert.Equal(NewsMessages.NotFound, (await gone.ReadJsonAsync()).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Only_the_admin_writes_and_everyone_signed_in_reads()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session);

        foreach (var token in new[] { session.Client, session.Trainer })
        {
            using var create = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.News, token, Body());
            using var update = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.News}/{id}", token, Body());
            using var delete = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.News}/{id}", token);
            using var upload = await UploadAsync(session, token, id, PngBytes);
            Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, upload.StatusCode);

            using var list = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.News, token);
            using var get = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.News}/{id}", token);
            Assert.Equal(HttpStatusCode.OK, list.StatusCode);
            Assert.Equal(HttpStatusCode.OK, get.StatusCode);
        }

        foreach (var (method, path) in new[]
        {
            (HttpMethod.Get, ApiRoutes.News),
            (HttpMethod.Get, $"{ApiRoutes.News}/{id}"),
            (HttpMethod.Get, $"{ApiRoutes.News}/{id}/image"),
            (HttpMethod.Post, ApiRoutes.News),
            (HttpMethod.Delete, $"{ApiRoutes.News}/{id}"),
        })
        {
            using var anonymous = await session.App.SendAsync(method, path, null, method == HttpMethod.Post ? Body() : null);
            Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        }

        using var stillThere = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.News}/{id}", session.Admin);
        Assert.Equal(HttpStatusCode.OK, stillThere.StatusCode);
    }

    [Fact]
    public async Task Validation_names_the_limits_on_create_and_on_edit()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session);

        var invalid = new { title = new string('a', FieldLengths.Title + 1), content = new string('b', FieldLengths.NewsContent + 1) };
        var empty = new { title = "  ", content = "" };

        foreach (var (method, path) in new[] { (HttpMethod.Post, ApiRoutes.News), (HttpMethod.Put, $"{ApiRoutes.News}/{id}") })
        {
            using var tooLong = await session.App.SendAsync(method, path, session.Admin, invalid);
            Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
            var json = await tooLong.ReadJsonAsync();
            Assert.Equal(NewsMessages.TitleLength, FieldError(json, NewsMessages.TitleField));
            Assert.Equal(NewsMessages.ContentLength, FieldError(json, NewsMessages.ContentField));
            Assert.Equal(NewsMessages.PublishedAtRequired, FieldError(json, NewsMessages.PublishedAtField));

            using var missing = await session.App.SendAsync(method, path, session.Admin, empty);
            var missingJson = await missing.ReadJsonAsync();
            Assert.Equal(NewsMessages.TitleRequired, FieldError(missingJson, NewsMessages.TitleField));
            Assert.Equal(NewsMessages.ContentRequired, FieldError(missingJson, NewsMessages.ContentField));
        }

        using var limit = await session.App.SendAsync(
            HttpMethod.Post,
            ApiRoutes.News,
            session.Admin,
            Body(new string('a', FieldLengths.Title), new string('b', FieldLengths.NewsContent)));
        Assert.Equal(HttpStatusCode.Created, limit.StatusCode);
    }

    [Fact]
    public async Task The_list_is_paged_capped_newest_first_and_carries_no_full_text()
    {
        await using var session = await StartAsync();
        var longText = new string('x', NewsMessages.ExcerptLength + 50);
        await CreateAsync(session, "Stara", DateTime.UtcNow.AddDays(-5).ToString("O"));
        await CreateAsync(session, "Nova", DateTime.UtcNow.AddHours(-1).ToString("O"), longText);
        await session.App.WithDbAsync(async context =>
        {
            var authorId = await context.Users.Where(user => user.Username == "boss").Select(user => user.Id).SingleAsync();
            context.News.AddRange(Enumerable.Range(0, 105).Select(index => new News
            {
                Title = $"Vijest {index}",
                Content = "x",
                PublishedAt = DateTime.UtcNow.AddDays(-10 - index),
                CreatedById = authorId,
            }));
            await context.SaveChangesAsync();
        });

        using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.News}?pageSize=1000", session.Client);
        var json = await response.ReadJsonAsync();
        var items = json.GetProperty("items");
        Assert.Equal(PagingConstants.MaxPageSize, items.GetArrayLength());
        Assert.Equal(107, json.GetProperty("totalCount").GetInt32());
        Assert.Equal("Nova", items[0].GetProperty("title").GetString());
        Assert.Equal("Stara", items[1].GetProperty("title").GetString());
        Assert.False(items[0].TryGetProperty("content", out _));
        Assert.Equal(new string('x', NewsMessages.ExcerptLength) + NewsMessages.ExcerptSuffix, items[0].GetProperty("excerpt").GetString());
        Assert.Equal("x", items[2].GetProperty("excerpt").GetString());

        using var secondPage = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.News}?page=2&pageSize=100", session.Client);
        Assert.Equal(7, (await secondPage.ReadJsonAsync()).GetProperty("items").GetArrayLength());
    }

    [Fact]
    public async Task Search_filters_by_title_in_the_database()
    {
        await using var session = await StartAsync();
        await CreateAsync(session, "Savjeti za početnike");
        await CreateAsync(session, "Novi planovi");

        using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.News}?search=planovi", session.Client);
        var json = await response.ReadJsonAsync();
        Assert.Equal(1, json.GetProperty("totalCount").GetInt32());
        Assert.Equal("Novi planovi", json.GetProperty("items")[0].GetProperty("title").GetString());

        using var tooLong = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.News}?search={new string('a', FieldLengths.Title + 1)}", session.Client);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    [Fact]
    public async Task A_future_item_is_hidden_from_client_and_trainer_everywhere_until_its_time_comes()
    {
        await using var session = await StartAsync();
        var visible = await CreateAsync(session, "Objavljena");
        var scheduled = await CreateAsync(session, "Zakazana", Future());
        using var upload = await UploadAsync(session, session.Admin, scheduled, PngBytes);
        Assert.Equal(HttpStatusCode.OK, upload.StatusCode);

        foreach (var token in new[] { session.Client, session.Trainer })
        {
            using var list = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.News, token);
            var json = await list.ReadJsonAsync();
            Assert.Equal(1, json.GetProperty("totalCount").GetInt32());
            Assert.Equal(visible, json.GetProperty("items")[0].GetProperty("id").GetInt32());

            using var details = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.News}/{scheduled}", token);
            Assert.Equal(HttpStatusCode.NotFound, details.StatusCode);
            using var image = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.News}/{scheduled}/image", token);
            Assert.Equal(HttpStatusCode.NotFound, image.StatusCode);
            using var search = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.News}?search=Zakazana", token);
            Assert.Equal(0, (await search.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
        }

        using var adminList = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.News, session.Admin);
        var items = (await adminList.ReadJsonAsync()).GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());
        Assert.Equal("Zakazana", items[0].GetProperty("title").GetString());
        Assert.True(items[0].GetProperty("isScheduled").GetBoolean());
        Assert.False(items[1].GetProperty("isScheduled").GetBoolean());

        using var adminDetails = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.News}/{scheduled}", session.Admin);
        Assert.Equal(HttpStatusCode.OK, adminDetails.StatusCode);
        Assert.True((await adminDetails.ReadJsonAsync()).GetProperty("isScheduled").GetBoolean());

        // Once the time has passed the item appears for everyone, without any other change.
        await session.App.WithDbAsync(async context =>
        {
            (await context.News.SingleAsync(news => news.Id == scheduled)).PublishedAt = DateTime.UtcNow.AddMinutes(-1);
            await context.SaveChangesAsync();
        });
        using var later = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.News}/{scheduled}", session.Client);
        Assert.Equal(HttpStatusCode.OK, later.StatusCode);
    }

    [Theory]
    [InlineData("2026-12-21T15:30:00+02:00", "2026-12-21T13:30:00")]
    [InlineData("2026-12-21T15:30:00Z", "2026-12-21T15:30:00")]
    [InlineData("2026-12-21T15:30:00", "2026-12-21T15:30:00")]
    [InlineData("2026-07-01T00:30:00-05:00", "2026-07-01T05:30:00")]
    public async Task The_publish_time_is_stored_as_utc_whatever_offset_the_client_sends(string sent, string expectedUtc)
    {
        await using var session = await StartAsync();

        var id = await CreateAsync(session, publishedAt: sent);

        var stored = await StoredPublishedAtAsync(session, id);
        Assert.Equal(DateTime.Parse(expectedUtc, System.Globalization.CultureInfo.InvariantCulture), stored);

        using var read = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.News}/{id}", session.Admin);
        Assert.EndsWith("Z", (await read.ReadJsonAsync()).GetProperty("publishedAt").GetString());
    }

    [Fact]
    public async Task A_real_image_is_stored_served_and_replaced_without_leaving_the_old_file()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session);

        using var first = await UploadAsync(session, session.Admin, id, PngBytes);
        var json = await first.ReadJsonAsync();
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.StartsWith($"/news/{id}/image?v=", json.GetProperty("imageUrl").GetString());
        var firstPath = Path.Combine(_uploads, (await ImagePathAsync(session, id))!);
        Assert.True(File.Exists(firstPath));
        Assert.StartsWith(ImageConstants.NewsFolder + "/", (await ImagePathAsync(session, id))!);

        using var download = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.News}/{id}/image", session.Client);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(ImageConstants.Png, download.Content.Headers.ContentType!.MediaType);
        Assert.Equal(ImageConstants.NoSniffHeaderValue, download.Headers.GetValues("X-Content-Type-Options").Single());

        using var second = await UploadAsync(session, session.Admin, id, JpegBytes, ImageConstants.Jpeg, "b.jpg");
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.False(File.Exists(firstPath));
        Assert.True(File.Exists(Path.Combine(_uploads, (await ImagePathAsync(session, id))!)));
    }

    [Fact]
    public async Task Wrong_files_and_oversize_images_are_refused_and_nothing_is_stored()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session);

        using var exe = await UploadAsync(session, session.Admin, id, ExeBytes, ImageConstants.Png, "virus.png");
        Assert.Equal(HttpStatusCode.BadRequest, exe.StatusCode);
        Assert.Equal(ImageMessages.WrongContent, FieldError(await exe.ReadJsonAsync(), "file"));

        using var svg = await UploadAsync(session, session.Admin, id, "<svg/>"u8.ToArray(), "image/svg+xml", "x.svg");
        Assert.Equal(ImageMessages.WrongType, FieldError(await svg.ReadJsonAsync(), "file"));

        using var missing = await UploadAsync(session, session.Admin, id, null);
        Assert.Equal(ImageMessages.Required, FieldError(await missing.ReadJsonAsync(), "file"));

        using var big = await UploadAsync(session, session.Admin, id, [.. PngBytes, .. new byte[SmallLimitBytes]]);
        Assert.Equal(HttpStatusCode.BadRequest, big.StatusCode);
        Assert.Contains("najviše", FieldError(await big.ReadJsonAsync(), "file"));

        using var unknown = await UploadAsync(session, session.Admin, id + 100, PngBytes);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);

        Assert.Null(await ImagePathAsync(session, id));
        Assert.False(Directory.Exists(Path.Combine(_uploads, ImageConstants.NewsFolder)));

        using var noImage = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.News}/{id}/image", session.Client);
        Assert.Equal(HttpStatusCode.NotFound, noImage.StatusCode);
        Assert.Equal(NewsMessages.NoImage, (await noImage.ReadJsonAsync()).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Deleting_an_item_removes_its_uploaded_image_but_never_a_seed_image()
    {
        await using var session = await StartAsync();
        var uploaded = await CreateAsync(session, "S slikom");
        using var upload = await UploadAsync(session, session.Admin, uploaded, PngBytes);
        var uploadedFile = Path.Combine(_uploads, (await ImagePathAsync(session, uploaded))!);
        Assert.True(File.Exists(uploadedFile));

        var seeded = await CreateAsync(session, "Sjeme");
        var seedFile = Path.Combine(_uploads, ImageConstants.NewsFolder, "seed-image.png");
        Directory.CreateDirectory(Path.GetDirectoryName(seedFile)!);
        await File.WriteAllBytesAsync(seedFile, PngBytes);
        await session.App.WithDbAsync(async context =>
        {
            (await context.News.SingleAsync(news => news.Id == seeded)).ImagePath = "news/seed-image.png";
            await context.SaveChangesAsync();
        });

        using var first = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.News}/{uploaded}", session.Admin);
        using var second = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.News}/{seeded}", session.Admin);

        Assert.Equal(HttpStatusCode.NoContent, first.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, second.StatusCode);
        Assert.False(File.Exists(uploadedFile));
        Assert.True(File.Exists(seedFile));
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
        var folder = Path.Combine(_uploads, ImageConstants.NewsFolder);
        Assert.Empty(Directory.Exists(folder) ? Directory.GetFiles(folder) : []);

        using var retry = await UploadAsync(session, session.Admin, id, PngBytes);
        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Single(Directory.GetFiles(folder));
    }

    [Fact]
    public async Task The_seed_adds_missing_sample_news_once_with_past_dates_and_the_admin_as_author()
    {
        await using var session = await StartAsync();
        await session.App.RegisterAsync(SeedNews.AuthorUsername);

        await session.App.WithDbAsync(context => NewsSeeder.SeedAsync(context, CancellationToken.None));
        await session.App.WithDbAsync(context => NewsSeeder.SeedAsync(context, CancellationToken.None));

        await session.App.WithDbAsync(async context =>
        {
            var news = await context.News.Include(item => item.CreatedBy).ToListAsync();
            Assert.Equal(SeedNews.All.Count, news.Count);
            Assert.All(news, item =>
            {
                Assert.True(item.PublishedAt < DateTime.UtcNow);
                Assert.Equal(SeedNews.AuthorUsername, item.CreatedBy.Username);
                Assert.NotNull(item.ImagePath);
            });

            // A deleted sample item is added again; one that exists is left alone.
            context.News.Remove(news[0]);
            news[1].Content = "Izmijenjeno";
            await context.SaveChangesAsync();
        });

        await session.App.WithDbAsync(context => NewsSeeder.SeedAsync(context, CancellationToken.None));

        await session.App.WithDbAsync(async context =>
        {
            Assert.Equal(SeedNews.All.Count, await context.News.CountAsync());
            Assert.Equal(1, await context.News.CountAsync(item => item.Content == "Izmijenjeno"));
        });
    }

    [Fact]
    public async Task The_seed_adds_nothing_without_the_author_account()
    {
        await using var session = await StartAsync();

        await session.App.WithDbAsync(context => NewsSeeder.SeedAsync(context, CancellationToken.None));

        await session.App.WithDbAsync(async context => Assert.Equal(0, await context.News.CountAsync()));
    }

    [Fact]
    public void Every_seed_news_image_exists_next_to_the_other_seed_images()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "SeedData", "Images");

        Assert.All(SeedNews.All, item => Assert.True(File.Exists(Path.Combine(folder, item.ImagePath)), item.ImagePath));
        Assert.Equal(SeedNews.All.Count, SeedNews.All.Select(item => item.Title).Distinct().Count());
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
