using System.Net;
using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace FitTrack.Api.Tests;

public class ReferenceDataTests
{
    public static TheoryData<string> Routes => new()
    {
        ApiRoutes.MuscleGroups,
        ApiRoutes.EquipmentTypes,
        ApiRoutes.SplitTypes,
    };

    private sealed record Session(TestApp App, string Admin, string Client) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private static async Task<Session> StartAsync(Action<IServiceCollection>? configureServices = null)
    {
        var app = await TestApp.StartAsync(configureServices: configureServices);
        await app.WithDbAsync(context => FitTrack.Api.Data.Seeding.RoleSeeder.SeedAsync(context, CancellationToken.None));

        var client = await app.RegisterAsync("client1");
        await app.RegisterAsync("boss");
        await app.WithDbAsync(async context =>
        {
            var admin = await context.Roles.SingleAsync(role => role.Name == AppRoles.Admin);
            var boss = await context.Users.SingleAsync(user => user.Username == "boss");
            boss.RoleId = admin.Id;
            await context.SaveChangesAsync();
        });

        // The role is a claim of the token, so the admin token is issued after the role change.
        using var login = await app.LoginAsync("boss", AuthTestHost.NewPassword);
        var adminToken = (await login.ReadJsonAsync()).GetProperty("token").GetString()!;
        return new Session(app, adminToken, client);
    }

    private static async Task<int> CreateAsync(Session session, string route, string name)
    {
        using var response = await session.App.SendAsync(HttpMethod.Post, route, session.Admin, new { name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("id").GetInt32();
    }

    // Adds a record that uses the item: an exercise for muscle groups and equipment, a plan for split types.
    private static async Task AddUsageAsync(TestApp app, string route, int id, bool isDeleted = false)
    {
        var trainerId = await app.UserIdAsync("client1");
        await app.WithDbAsync(async context =>
        {
            if (route == ApiRoutes.SplitTypes)
            {
                context.Plans.Add(new Plan
                {
                    Name = "Plan",
                    TrainerId = trainerId,
                    SplitTypeId = id,
                    DurationWeeks = 4,
                    Price = 10,
                    IsDeleted = isDeleted,
                });
            }
            else
            {
                var muscleGroupId = route == ApiRoutes.MuscleGroups ? id : (await EnsureAsync<MuscleGroup>(context)).Id;
                var equipmentId = route == ApiRoutes.EquipmentTypes ? id : (await EnsureAsync<EquipmentType>(context)).Id;
                context.Exercises.Add(new Exercise
                {
                    Name = "Čučanj",
                    MuscleGroupId = muscleGroupId,
                    EquipmentTypeId = equipmentId,
                    IsDeleted = isDeleted,
                });
            }

            await context.SaveChangesAsync();
        });
    }

    private static async Task<TEntity> EnsureAsync<TEntity>(FitTrack.Api.Data.FitTrackDbContext context)
        where TEntity : class, IReferenceData, new()
    {
        var existing = await context.Set<TEntity>().FirstOrDefaultAsync(item => item.Name == "Druga");
        if (existing is not null)
        {
            return existing;
        }

        var created = new TEntity { Name = "Druga" };
        context.Set<TEntity>().Add(created);
        await context.SaveChangesAsync();
        return created;
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Admin_can_create_read_rename_and_delete(string route)
    {
        await using var session = await StartAsync();

        var id = await CreateAsync(session, route, "Noge");

        using var read = await session.App.SendAsync(HttpMethod.Get, $"{route}/{id}", session.Admin);
        Assert.Equal("Noge", (await read.ReadJsonAsync()).GetProperty("name").GetString());

        using var renamed = await session.App.SendAsync(HttpMethod.Put, $"{route}/{id}", session.Admin, new { name = "Leđa" });
        var json = await renamed.ReadJsonAsync();
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal("Leđa", json.GetProperty("name").GetString());
        Assert.Equal(0, json.GetProperty("usageCount").GetInt32());

        using var deleted = await session.App.SendAsync(HttpMethod.Delete, $"{route}/{id}", session.Admin);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var gone = await session.App.SendAsync(HttpMethod.Get, $"{route}/{id}", session.Admin);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Client_reads_but_gets_403_on_every_write(string route)
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session, route, "Noge");

        using var list = await session.App.SendAsync(HttpMethod.Get, route, session.Client);
        using var all = await session.App.SendAsync(HttpMethod.Get, $"{route}/all", session.Client);
        using var post = await session.App.SendAsync(HttpMethod.Post, route, session.Client, new { name = "Ruke" });
        using var put = await session.App.SendAsync(HttpMethod.Put, $"{route}/{id}", session.Client, new { name = "Ruke" });
        using var delete = await session.App.SendAsync(HttpMethod.Delete, $"{route}/{id}", session.Client);

        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Equal(HttpStatusCode.OK, all.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, post.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, put.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Anonymous_calls_get_401(string route)
    {
        await using var session = await StartAsync();

        using var list = await session.App.SendAsync(HttpMethod.Get, route, null);
        using var all = await session.App.SendAsync(HttpMethod.Get, $"{route}/all", null);

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, all.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Unknown_id_gives_404(string route)
    {
        await using var session = await StartAsync();

        using var put = await session.App.SendAsync(HttpMethod.Put, $"{route}/999", session.Admin, new { name = "Ruke" });
        using var delete = await session.App.SendAsync(HttpMethod.Delete, $"{route}/999", session.Admin);

        Assert.Equal(HttpStatusCode.NotFound, put.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Duplicate_name_gives_409_also_when_only_the_letter_case_differs(string route)
    {
        await using var session = await StartAsync();
        await CreateAsync(session, route, "Noge");

        foreach (var name in new[] { "Noge", "noge", "NOGE" })
        {
            using var response = await session.App.SendAsync(HttpMethod.Post, route, session.Admin, new { name });
            var errors = (await response.ReadJsonAsync()).GetProperty("errors");

            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
            Assert.NotEmpty(errors.GetProperty("name")[0].GetString()!);
        }
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Renaming_to_the_name_of_another_item_gives_409(string route)
    {
        await using var session = await StartAsync();
        await CreateAsync(session, route, "Noge");
        var id = await CreateAsync(session, route, "Ruke");

        using var response = await session.App.SendAsync(HttpMethod.Put, $"{route}/{id}", session.Admin, new { name = "NOGE" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Saving_an_item_with_its_own_name_is_not_a_duplicate(string route)
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session, route, "Noge");

        using var same = await session.App.SendAsync(HttpMethod.Put, $"{route}/{id}", session.Admin, new { name = "Noge" });
        using var recased = await session.App.SendAsync(HttpMethod.Put, $"{route}/{id}", session.Admin, new { name = "NOGE" });

        Assert.Equal(HttpStatusCode.OK, same.StatusCode);
        Assert.Equal(HttpStatusCode.OK, recased.StatusCode);
        Assert.Equal("NOGE", (await recased.ReadJsonAsync()).GetProperty("name").GetString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t \n")]
    public async Task Empty_or_whitespace_name_gives_400_with_a_field_message(string name)
    {
        await using var session = await StartAsync();

        using var response = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.MuscleGroups, session.Admin, new { name });
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ValidationMessages.ReferenceNameRequired, errors.GetProperty("name")[0].GetString());
    }

    [Fact]
    public async Task Missing_name_and_a_whitespace_name_on_edit_are_rejected_like_on_create()
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session, ApiRoutes.MuscleGroups, "Noge");

        using var blank = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.MuscleGroups}/{id}", session.Admin, new { name = "  " });
        using var missing = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.MuscleGroups}/{id}", session.Admin, new { });

        Assert.Equal(HttpStatusCode.BadRequest, blank.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
    }

    [Fact]
    public async Task Name_over_the_limit_gives_400_and_the_limit_itself_is_accepted()
    {
        await using var session = await StartAsync();

        using var tooLong = await session.App.SendAsync(
            HttpMethod.Post, ApiRoutes.MuscleGroups, session.Admin, new { name = new string('a', FieldLengths.Name + 1) });
        using var atLimit = await session.App.SendAsync(
            HttpMethod.Post, ApiRoutes.MuscleGroups, session.Admin, new { name = new string('a', FieldLengths.Name) });

        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(
            ValidationMessages.ReferenceNameLength,
            (await tooLong.ReadJsonAsync()).GetProperty("errors").GetProperty("name")[0].GetString());
        Assert.Equal(HttpStatusCode.Created, atLimit.StatusCode);
    }

    [Fact]
    public async Task Name_is_trimmed_before_it_is_saved_and_compared()
    {
        await using var session = await StartAsync();

        var id = await CreateAsync(session, ApiRoutes.MuscleGroups, "  Noge  ");
        using var duplicate = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.MuscleGroups, session.Admin, new { name = "Noge " });
        using var read = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.MuscleGroups}/{id}", session.Admin);

        Assert.Equal("Noge", (await read.ReadJsonAsync()).GetProperty("name").GetString());
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Deleting_an_item_in_use_gives_409_with_the_usage_and_keeps_the_item(string route)
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session, route, "Noge");
        await AddUsageAsync(session.App, route, id);
        await AddUsageAsync(session.App, route, id);

        using var response = await session.App.SendAsync(HttpMethod.Delete, $"{route}/{id}", session.Admin);
        var detail = (await response.ReadJsonAsync()).GetProperty("detail").GetString()!;

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("(broj ", detail);
        Assert.EndsWith(": 2).", detail);

        using var read = await session.App.SendAsync(HttpMethod.Get, $"{route}/{id}", session.Admin);
        Assert.Equal(2, (await read.ReadJsonAsync()).GetProperty("usageCount").GetInt32());
    }

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task A_soft_deleted_record_still_blocks_the_delete(string route)
    {
        await using var session = await StartAsync();
        var id = await CreateAsync(session, route, "Noge");
        await AddUsageAsync(session.App, route, id, isDeleted: true);

        using var response = await session.App.SendAsync(HttpMethod.Delete, $"{route}/{id}", session.Admin);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_rejected_by_the_database_after_the_check_gives_the_same_409()
    {
        TestApp? app = null;
        var target = 0;
        var interceptor = new RaceInterceptor(() => AddUsageAsync(app!, ApiRoutes.MuscleGroups, target));
        await using var session = await StartAsync(services => services.ConfigureDbContext<FitTrack.Api.Data.FitTrackDbContext>(
            options => options.AddInterceptors(interceptor)));
        app = session.App;
        target = await CreateAsync(session, ApiRoutes.MuscleGroups, "Noge");
        interceptor.Armed = true;

        using var response = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.MuscleGroups}/{target}", session.Admin);
        var detail = (await response.ReadJsonAsync()).GetProperty("detail").GetString()!;

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.StartsWith("Mišićna grupa se ne može obrisati", detail);
        Assert.EndsWith(": 1).", detail);
    }


    private sealed class RaceInterceptor(Func<Task> concurrentWrite) : SaveChangesInterceptor
    {
        public bool Armed { get; set; }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (Armed && eventData.Context!.ChangeTracker.Entries<MuscleGroup>().Any(entry => entry.State == EntityState.Deleted))
            {
                Armed = false;
                await concurrentWrite();
                throw new DbUpdateException("Foreign key violation.");
            }

            return result;
        }
    }

    [Fact]
    public async Task List_searches_in_the_database_and_reports_the_usage_count()
    {
        await using var session = await StartAsync();
        var used = await CreateAsync(session, ApiRoutes.MuscleGroups, "Gornja prsa");
        await CreateAsync(session, ApiRoutes.MuscleGroups, "Leđa");
        await AddUsageAsync(session.App, ApiRoutes.MuscleGroups, used);

        using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.MuscleGroups}?search=%20prsa%20", session.Admin);
        var json = await response.ReadJsonAsync();

        Assert.Equal(1, json.GetProperty("totalCount").GetInt32());
        var item = json.GetProperty("items")[0];
        Assert.Equal("Gornja prsa", item.GetProperty("name").GetString());
        Assert.Equal(1, item.GetProperty("usageCount").GetInt32());
    }

    [Fact]
    public async Task List_is_paged_newest_first_and_the_page_size_is_capped()
    {
        await using var session = await StartAsync();
        for (var i = 0; i < 3; i++)
        {
            await CreateAsync(session, ApiRoutes.EquipmentTypes, $"Sprava {i}");
        }

        using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.EquipmentTypes}?pageSize=1000", session.Admin);
        var json = await response.ReadJsonAsync();

        Assert.Equal(PagingConstants.MaxPageSize, json.GetProperty("pageSize").GetInt32());
        Assert.Equal("Sprava 2", json.GetProperty("items")[0].GetProperty("name").GetString());

        using var second = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.EquipmentTypes}?page=2&pageSize=2", session.Admin);
        var secondJson = await second.ReadJsonAsync();
        Assert.Equal(1, secondJson.GetProperty("items").GetArrayLength());
        Assert.Equal(3, secondJson.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Too_long_search_gives_400()
    {
        await using var session = await StartAsync();

        using var response = await session.App.SendAsync(
            HttpMethod.Get, $"{ApiRoutes.MuscleGroups}?search={new string('a', FieldLengths.Name + 1)}", session.Admin);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task All_returns_every_item_sorted_by_name_without_paging()
    {
        await using var session = await StartAsync();
        await CreateAsync(session, ApiRoutes.SplitTypes, "Push Pull Legs");
        await CreateAsync(session, ApiRoutes.SplitTypes, "Cijelo tijelo");

        using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.SplitTypes}/all", session.Client);
        var items = (await response.ReadJsonAsync()).EnumerateArray().Select(item => item.GetProperty("name").GetString()).ToList();

        Assert.Equal(["Cijelo tijelo", "Push Pull Legs"], items);
    }

    [Fact]
    public async Task All_is_served_from_the_cache_and_every_write_invalidates_it()
    {
        await using var session = await StartAsync();
        var route = $"{ApiRoutes.MuscleGroups}/all";
        var first = await CreateAsync(session, ApiRoutes.MuscleGroups, "Noge");

        Assert.Equal(["Noge"], await NamesAsync(session, route));

        // A row added behind the API's back is not seen while the list is cached.
        await session.App.WithDbAsync(async context =>
        {
            context.MuscleGroups.Add(new MuscleGroup { Name = "Skriveno" });
            await context.SaveChangesAsync();
        });
        Assert.Equal(["Noge"], await NamesAsync(session, route));

        // A create, an update and a delete each drop the cached list.
        var second = await CreateAsync(session, ApiRoutes.MuscleGroups, "Ruke");
        Assert.Equal(["Noge", "Ruke", "Skriveno"], await NamesAsync(session, route));

        using var renamed = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.MuscleGroups}/{first}", session.Admin, new { name = "Listovi" });
        Assert.Equal(["Listovi", "Ruke", "Skriveno"], await NamesAsync(session, route));

        using var deleted = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.MuscleGroups}/{second}", session.Admin);
        Assert.Equal(["Listovi", "Skriveno"], await NamesAsync(session, route));
    }

    [Fact]
    public async Task A_rejected_write_keeps_the_cached_list()
    {
        await using var session = await StartAsync();
        await CreateAsync(session, ApiRoutes.MuscleGroups, "Noge");
        var route = $"{ApiRoutes.MuscleGroups}/all";
        await NamesAsync(session, route);
        await session.App.WithDbAsync(async context =>
        {
            context.MuscleGroups.Add(new MuscleGroup { Name = "Skriveno" });
            await context.SaveChangesAsync();
        });

        using var duplicate = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.MuscleGroups, session.Admin, new { name = "noge" });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(["Noge"], await NamesAsync(session, route));
    }

    private static async Task<List<string?>> NamesAsync(Session session, string route)
    {
        using var response = await session.App.SendAsync(HttpMethod.Get, route, session.Admin);
        return (await response.ReadJsonAsync()).EnumerateArray().Select(item => item.GetProperty("name").GetString()).ToList();
    }
}
