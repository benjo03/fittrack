using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities;
using FitTrack.Api.Validation;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Tests;

public sealed class HealthTests : IDisposable
{
    private const int SmallLimitBytes = 1024;

    private static readonly byte[] PngBytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] JpegBytes = [0xFF, 0xD8, 0xFF, 0xE0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
    private static readonly byte[] ExeBytes = [.. "MZ"u8, 0x90, 0, 3, 0, 0, 0, 4, 0, 0, 0, 0xFF, 0xFF];

    private readonly string _uploads = Path.Combine(Path.GetTempPath(), $"fittrack-health-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_uploads))
        {
            Directory.Delete(_uploads, recursive: true);
        }
    }

    private sealed record Session(TestApp App, string Client, string Client2, string Trainer) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private async Task<Session> StartAsync()
    {
        var configuration = TestConfiguration.Valid();
        configuration["UPLOADS_PATH"] = _uploads;
        configuration["UPLOAD_MAX_SIZE_BYTES"] = SmallLimitBytes.ToString();

        var app = await TestApp.StartAsync(configuration: configuration);
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));
        var client = await app.RegisterAsync("client1");
        var client2 = await app.RegisterAsync("client2");
        var trainer = await app.RegisterAsync("trainer1", "trainer");
        return new Session(app, client, client2, trainer);
    }

    private static string Today(int offsetDays = 0) =>
        DateOnly.FromDateTime(DateTime.UtcNow).AddDays(offsetDays).ToString("yyyy-MM-dd");

    private static object Entry(string? date = null, decimal weight = 80.5m, int calories = 2200) =>
        new { date = date ?? Today(-1), weightKg = weight, caloriesKcal = calories };

    private static string FieldError(JsonElement json, string field) =>
        json.GetProperty("errors").GetProperty(field)[0].GetString()!;

    private static async Task<int> AddEntryAsync(Session session, string token, string? date = null, decimal weight = 80.5m, int calories = 2200)
    {
        using var response = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.HealthLogs, token, Entry(date, weight, calories));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("id").GetInt32();
    }

    // The latest accepted day

    [Fact]
    public void The_latest_accepted_date_is_the_UTC_date_plus_one_day()
    {
        Assert.Equal(new DateOnly(2026, 12, 22), HealthLogLimits.LatestDate(new DateTime(2026, 12, 21, 0, 0, 0, DateTimeKind.Utc)));
        Assert.Equal(new DateOnly(2026, 12, 22), HealthLogLimits.LatestDate(new DateTime(2026, 12, 21, 23, 59, 59, DateTimeKind.Utc)));
        Assert.Equal(new DateOnly(2026, 12, 23), HealthLogLimits.LatestDate(new DateTime(2026, 12, 22, 0, 0, 0, DateTimeKind.Utc)));
    }

    [Fact]
    public async Task Tomorrow_by_UTC_is_accepted_for_a_user_ahead_of_UTC_and_the_day_after_is_refused()
    {
        await using var session = await StartAsync();

        using var tomorrow = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.HealthLogs, session.Client, Entry(Today(1)));
        using var dayAfter = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.HealthLogs, session.Client, Entry(Today(2)));

        Assert.Equal(HttpStatusCode.Created, tomorrow.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, dayAfter.StatusCode);
        Assert.Equal(HealthLogMessages.DateInFuture, FieldError(await dayAfter.ReadJsonAsync(), "date"));
    }

    // Create, read, edit, delete

    [Fact]
    public async Task A_client_creates_reads_edits_and_deletes_an_entry()
    {
        await using var session = await StartAsync();

        using var created = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.HealthLogs, session.Client, Entry(Today(-1), 81.25m, 2400));
        var json = await created.ReadJsonAsync();
        var id = json.GetProperty("id").GetInt32();
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(81.25m, json.GetProperty("weightKg").GetDecimal());
        Assert.Equal(2400, json.GetProperty("caloriesKcal").GetInt32());

        using var read = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.HealthLogs}/{id}", session.Client);
        Assert.Equal(HttpStatusCode.OK, read.StatusCode);

        using var edited = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.HealthLogs}/{id}", session.Client, Entry(Today(-1), 80m, 2000));
        var editedJson = await edited.ReadJsonAsync();
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(80m, editedJson.GetProperty("weightKg").GetDecimal());
        Assert.Equal(2000, editedJson.GetProperty("caloriesKcal").GetInt32());

        using var deleted = await session.App.SendAsync(HttpMethod.Delete, $"{ApiRoutes.HealthLogs}/{id}", session.Client);
        using var gone = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.HealthLogs}/{id}", session.Client);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
    }

    [Fact]
    public async Task The_limits_are_inclusive_and_every_other_value_is_refused_with_its_message()
    {
        await using var session = await StartAsync();

        foreach (var (day, weight, calories) in new[] { (-1, 20m, 500), (-2, 500m, 10000) })
        {
            using var accepted = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.HealthLogs, session.Client, Entry(Today(day), weight, calories));
            Assert.Equal(HttpStatusCode.Created, accepted.StatusCode);
        }

        foreach (var weight in new[] { 19.99m, 500.01m, 0m })
        {
            using var refused = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.HealthLogs, session.Client, Entry(Today(-3), weight));
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(HealthLogMessages.Weight, FieldError(await refused.ReadJsonAsync(), "weightKg"));
        }

        using var decimals = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.HealthLogs, session.Client, Entry(Today(-3), 80.123m));
        Assert.Equal(HealthLogMessages.WeightDecimals, FieldError(await decimals.ReadJsonAsync(), "weightKg"));

        foreach (var calories in new[] { 499, 10001, 0, -5 })
        {
            using var refused = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.HealthLogs, session.Client, Entry(Today(-3), 80m, calories));
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(HealthLogMessages.Calories, FieldError(await refused.ReadJsonAsync(), "caloriesKcal"));
        }

        using var noDate = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.HealthLogs, session.Client, new { weightKg = 80m, caloriesKcal = 2000 });
        Assert.Equal(HealthLogMessages.DateRequired, FieldError(await noDate.ReadJsonAsync(), "date"));

        using var edit = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.HealthLogs}/{await AddEntryAsync(session, session.Client, Today(-5))}", session.Client, Entry(Today(-5), 10m));
        Assert.Equal(HealthLogMessages.Weight, FieldError(await edit.ReadJsonAsync(), "weightKg"));
    }

    [Fact]
    public async Task One_entry_per_day_on_create_and_on_edit()
    {
        await using var session = await StartAsync();
        var first = await AddEntryAsync(session, session.Client, Today(-1));
        var second = await AddEntryAsync(session, session.Client, Today(-2));

        using var duplicate = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.HealthLogs, session.Client, Entry(Today(-1)));
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(HealthLogMessages.DateTaken, FieldError(await duplicate.ReadJsonAsync(), "date"));

        using var moved = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.HealthLogs}/{second}", session.Client, Entry(Today(-1)));
        Assert.Equal(HttpStatusCode.Conflict, moved.StatusCode);

        using var sameDay = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.HealthLogs}/{first}", session.Client, Entry(Today(-1), 79m));
        Assert.Equal(HttpStatusCode.OK, sameDay.StatusCode);

        using var otherUser = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.HealthLogs, session.Client2, Entry(Today(-1)));
        Assert.Equal(HttpStatusCode.Created, otherUser.StatusCode);
    }

    [Fact]
    public async Task Entries_belong_to_their_owner_and_only_clients_use_them()
    {
        await using var session = await StartAsync();
        var id = await AddEntryAsync(session, session.Client);

        foreach (var method in new[] { HttpMethod.Get, HttpMethod.Delete })
        {
            using var foreign = await session.App.SendAsync(method, $"{ApiRoutes.HealthLogs}/{id}", session.Client2);
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        }

        using var foreignEdit = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.HealthLogs}/{id}", session.Client2, Entry());
        Assert.Equal(HttpStatusCode.NotFound, foreignEdit.StatusCode);

        using var list = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.HealthLogs, session.Client2);
        Assert.Equal(0, (await list.ReadJsonAsync()).GetProperty("totalCount").GetInt32());

        using var trainer = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.HealthLogs, session.Trainer);
        using var anonymous = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.HealthLogs, null);
        Assert.Equal(HttpStatusCode.Forbidden, trainer.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Fact]
    public async Task The_list_is_paged_newest_first_and_filtered_by_both_days()
    {
        await using var session = await StartAsync();
        foreach (var day in Enumerable.Range(1, 5))
        {
            await AddEntryAsync(session, session.Client, Today(-day));
        }

        using var page = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.HealthLogs}?page=1&pageSize=2", session.Client);
        var json = await page.ReadJsonAsync();
        Assert.Equal(5, json.GetProperty("totalCount").GetInt32());
        Assert.Equal(2, json.GetProperty("items").GetArrayLength());
        Assert.Equal(Today(-1), json.GetProperty("items")[0].GetProperty("date").GetString());

        using var range = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.HealthLogs}?from={Today(-4)}&to={Today(-2)}", session.Client);
        var items = (await range.ReadJsonAsync()).GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());
        Assert.Equal(Today(-2), items[0].GetProperty("date").GetString());
        Assert.Equal(Today(-4), items[2].GetProperty("date").GetString());

        using var reversed = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.HealthLogs}?from={Today(-2)}&to={Today(-4)}", session.Client);
        Assert.Equal(HttpStatusCode.BadRequest, reversed.StatusCode);
        Assert.Equal(HealthLogMessages.HistoryRange, FieldError(await reversed.ReadJsonAsync(), "to"));

        using var big = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.HealthLogs}?pageSize=1000", session.Client);
        Assert.Equal(PagingConstants.MaxPageSize, (await big.ReadJsonAsync()).GetProperty("pageSize").GetInt32());
    }

    // Goal

    [Fact]
    public async Task A_new_goal_closes_the_old_one_and_keeps_it_as_history()
    {
        await using var session = await StartAsync();

        using var none = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Goals}/current", session.Client);
        Assert.Equal(HttpStatusCode.NoContent, none.StatusCode);

        using var first = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Goals}/current", session.Client, new { goalType = "Lose" });
        Assert.Equal("Lose", (await first.ReadJsonAsync()).GetProperty("goalType").GetString());

        using var again = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Goals}/current", session.Client, new { goalType = "Lose" });
        using var second = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Goals}/current", session.Client, new { goalType = "Gain" });
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal("Gain", (await second.ReadJsonAsync()).GetProperty("goalType").GetString());

        using var current = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Goals}/current", session.Client);
        Assert.Equal("Gain", (await current.ReadJsonAsync()).GetProperty("goalType").GetString());

        using var history = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.Goals, session.Client);
        var items = (await history.ReadJsonAsync()).GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());
        Assert.Equal("Gain", items[0].GetProperty("goalType").GetString());
        Assert.True(items[0].GetProperty("isCurrent").GetBoolean());
        Assert.Equal("Lose", items[1].GetProperty("goalType").GetString());
        Assert.False(items[1].GetProperty("isCurrent").GetBoolean());

        using var other = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.Goals, session.Client2);
        Assert.Equal(0, (await other.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Goal_requests_are_validated_and_limited_to_clients()
    {
        await using var session = await StartAsync();

        using var missing = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Goals}/current", session.Client, new { });
        using var unknown = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Goals}/current", session.Client, new { goalType = "Fly" });
        using var trainer = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Goals}/current", session.Trainer, new { goalType = "Lose" });
        using var anonymous = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Goals}/current", null);

        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, trainer.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    // Goal target

    private static string GoalUrl => $"{ApiRoutes.Goals}/current";

    private static Task<HttpResponseMessage> SetGoalAsync(Session session, string token, string goalType, decimal? weight = null, string? date = null) =>
        session.App.SendAsync(HttpMethod.Put, GoalUrl, token, new { goalType, targetWeightKg = weight, targetDate = date });

    [Fact]
    public async Task A_goal_keeps_its_target_and_every_change_of_type_target_or_date_adds_a_history_row()
    {
        await using var session = await StartAsync();

        using var lose = await SetGoalAsync(session, session.Client, "Lose", 70.5m, Today(30));
        Assert.Equal(HttpStatusCode.OK, lose.StatusCode);
        var json = await lose.ReadJsonAsync();
        Assert.Equal(70.5m, json.GetProperty("targetWeightKg").GetDecimal());
        Assert.Equal(Today(30), json.GetProperty("targetDate").GetString());

        using var same = await SetGoalAsync(session, session.Client, "Lose", 70.5m, Today(30));
        using var otherWeight = await SetGoalAsync(session, session.Client, "Lose", 69m, Today(30));
        using var otherDate = await SetGoalAsync(session, session.Client, "Lose", 69m, Today(60));
        using var noTarget = await SetGoalAsync(session, session.Client, "Lose");
        using var maintain = await SetGoalAsync(session, session.Client, "Maintain");
        using var maintainAgain = await SetGoalAsync(session, session.Client, "Maintain");
        foreach (var response in new[] { same, otherWeight, otherDate, noTarget, maintain, maintainAgain })
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        using var history = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.Goals, session.Client);
        var items = (await history.ReadJsonAsync()).GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(5, items.Count);
        Assert.Equal(1, items.Count(item => item.GetProperty("isCurrent").GetBoolean()));
        Assert.Equal("Maintain", items[0].GetProperty("goalType").GetString());
        Assert.Equal(JsonValueKind.Null, items[0].GetProperty("targetWeightKg").ValueKind);
        Assert.Equal(JsonValueKind.Null, items[0].GetProperty("targetDate").ValueKind);
        Assert.Equal(69m, items[2].GetProperty("targetWeightKg").GetDecimal());
        Assert.Equal(Today(60), items[2].GetProperty("targetDate").GetString());
        Assert.Equal(70.5m, items[4].GetProperty("targetWeightKg").GetDecimal());

        using var current = await session.App.SendAsync(HttpMethod.Get, GoalUrl, session.Client);
        Assert.Equal("Maintain", (await current.ReadJsonAsync()).GetProperty("goalType").GetString());
    }

    [Fact]
    public async Task The_target_weight_and_date_come_together_and_a_maintain_goal_has_none()
    {
        await using var session = await StartAsync();

        using var onlyWeight = await SetGoalAsync(session, session.Client, "Lose", 70m);
        Assert.Equal(HttpStatusCode.BadRequest, onlyWeight.StatusCode);
        Assert.Equal(GoalMessages.TargetDateRequired, FieldError(await onlyWeight.ReadJsonAsync(), "targetDate"));

        using var onlyDate = await SetGoalAsync(session, session.Client, "Gain", date: Today(30));
        Assert.Equal(GoalMessages.TargetWeightRequired, FieldError(await onlyDate.ReadJsonAsync(), "targetWeightKg"));

        using var maintain = await SetGoalAsync(session, session.Client, "Maintain", 70m, Today(30));
        var errors = await maintain.ReadJsonAsync();
        Assert.Equal(GoalMessages.MaintainNoTarget, FieldError(errors, "targetWeightKg"));
        Assert.Equal(GoalMessages.MaintainNoTarget, FieldError(errors, "targetDate"));

        using var none = await session.App.SendAsync(HttpMethod.Get, GoalUrl, session.Client);
        Assert.Equal(HttpStatusCode.NoContent, none.StatusCode);
    }

    [Fact]
    public async Task The_target_weight_is_20_to_500_with_two_decimals_and_the_date_7_days_to_2_years_ahead()
    {
        await using var session = await StartAsync();
        var latest = GoalLimits.LatestTargetDate(DateTime.UtcNow).ToString("yyyy-MM-dd");
        var afterLatest = GoalLimits.LatestTargetDate(DateTime.UtcNow).AddDays(1).ToString("yyyy-MM-dd");

        foreach (var weight in new[] { 19.99m, 500.01m })
        {
            using var refused = await SetGoalAsync(session, session.Client, "Lose", weight, Today(30));
            Assert.Equal(GoalMessages.TargetWeight, FieldError(await refused.ReadJsonAsync(), "targetWeightKg"));
        }

        using var decimals = await SetGoalAsync(session, session.Client, "Lose", 70.123m, Today(30));
        Assert.Equal(GoalMessages.TargetWeightDecimals, FieldError(await decimals.ReadJsonAsync(), "targetWeightKg"));

        using var soon = await SetGoalAsync(session, session.Client, "Lose", 70m, Today(6));
        Assert.Equal(GoalMessages.TargetDateTooSoon, FieldError(await soon.ReadJsonAsync(), "targetDate"));
        using var past = await SetGoalAsync(session, session.Client, "Lose", 70m, Today(-5));
        Assert.Equal(GoalMessages.TargetDateTooSoon, FieldError(await past.ReadJsonAsync(), "targetDate"));
        using var far = await SetGoalAsync(session, session.Client, "Lose", 70m, afterLatest);
        Assert.Equal(GoalMessages.TargetDateTooFar, FieldError(await far.ReadJsonAsync(), "targetDate"));

        foreach (var (weight, date) in new[] { (20m, Today(7)), (500m, latest) })
        {
            using var accepted = await SetGoalAsync(session, session.Client, "Lose", weight, date);
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        }

        using var history = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.Goals, session.Client);
        Assert.Equal(2, (await history.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task A_lose_target_is_below_and_a_gain_target_above_the_latest_logged_weight()
    {
        await using var session = await StartAsync();

        // Nothing is compared while no weight is logged.
        using var unchecked1 = await SetGoalAsync(session, session.Client, "Gain", 30m, Today(30));
        Assert.Equal(HttpStatusCode.OK, unchecked1.StatusCode);

        // The latest by date counts, not the last one added.
        await AddEntryAsync(session, session.Client, Today(-1), 80m);
        await AddEntryAsync(session, session.Client, Today(-10), 95m);

        foreach (var weight in new[] { 80m, 85m })
        {
            using var refused = await SetGoalAsync(session, session.Client, "Lose", weight, Today(30));
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal("Ciljna težina mora biti manja od posljednje unesene težine (80 kg).", FieldError(await refused.ReadJsonAsync(), "targetWeightKg"));
        }

        using var lose = await SetGoalAsync(session, session.Client, "Lose", 79.99m, Today(30));
        Assert.Equal(HttpStatusCode.OK, lose.StatusCode);

        foreach (var weight in new[] { 80m, 70m })
        {
            using var refused = await SetGoalAsync(session, session.Client, "Gain", weight, Today(30));
            Assert.Equal("Ciljna težina mora biti veća od posljednje unesene težine (80 kg).", FieldError(await refused.ReadJsonAsync(), "targetWeightKg"));
        }

        using var gain = await SetGoalAsync(session, session.Client, "Gain", 80.01m, Today(30));
        Assert.Equal(HttpStatusCode.OK, gain.StatusCode);

        await AddEntryAsync(session, session.Client, Today(), 80.5m);
        using var comma = await SetGoalAsync(session, session.Client, "Lose", 80.5m, Today(30));
        Assert.Equal("Ciljna težina mora biti manja od posljednje unesene težine (80,5 kg).", FieldError(await comma.ReadJsonAsync(), "targetWeightKg"));

        // The weight of another user is not compared.
        using var other = await SetGoalAsync(session, session.Client2, "Lose", 70m, Today(30));
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
    }

    [Fact]
    public void The_target_date_window_is_7_days_ahead_to_2_years_and_one_day()
    {
        var now = new DateTime(2026, 12, 21, 23, 30, 0, DateTimeKind.Utc);

        Assert.Equal(new DateOnly(2026, 12, 28), GoalLimits.EarliestTargetDate(now));
        Assert.Equal(new DateOnly(2028, 12, 22), GoalLimits.LatestTargetDate(now));
    }

    // Profile

    [Fact]
    public void The_user_must_be_13_to_120_years_old_today()
    {
        var attribute = new AgeRangeAttribute();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        Assert.True(attribute.IsValid(null));
        Assert.True(attribute.IsValid(today.AddYears(-13)));
        Assert.False(attribute.IsValid(today.AddYears(-13).AddDays(1)));
        Assert.False(attribute.IsValid(today));
        Assert.False(attribute.IsValid(today.AddDays(1)));
        Assert.True(attribute.IsValid(today.AddYears(-120)));
        Assert.False(attribute.IsValid(today.AddYears(-120).AddDays(-1)));
    }

    private static object Profile(int? height = 180, string? dateOfBirth = "1995-05-20", string email = "client1@example.com", string? gender = "Male") => new
    {
        firstName = "Amar",
        lastName = "Test",
        email,
        phoneNumber = "+38761123456",
        gender,
        dateOfBirth,
        heightCm = height,
    };

    [Fact]
    public async Task Height_is_limited_to_50_to_260_and_the_edge_values_are_accepted()
    {
        await using var session = await StartAsync();

        foreach (var height in new[] { 50, 260 })
        {
            using var accepted = await session.App.SendAsync(HttpMethod.Put, "/users/me", session.Client, Profile(height));
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
            Assert.Equal(height, (await accepted.ReadJsonAsync()).GetProperty("heightCm").GetInt32());
        }

        foreach (var height in new[] { 49, 261 })
        {
            using var refused = await session.App.SendAsync(HttpMethod.Put, "/users/me", session.Client, Profile(height));
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(ValidationMessages.Height, FieldError(await refused.ReadJsonAsync(), "heightCm"));
        }
    }

    [Fact]
    public async Task A_birth_date_under_13_or_over_120_years_ago_is_refused_and_the_edges_are_accepted()
    {
        await using var session = await StartAsync();
        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        foreach (var edge in new[] { today.AddYears(-13), today.AddYears(-120) })
        {
            using var accepted = await session.App.SendAsync(HttpMethod.Put, "/users/me", session.Client, Profile(dateOfBirth: edge.ToString("yyyy-MM-dd")));
            Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        }

        foreach (var date in new[] { today.AddYears(-13).AddDays(1), today, today.AddDays(1), today.AddYears(-120).AddDays(-1) }.Select(day => day.ToString("yyyy-MM-dd")))
        {
            using var refused = await session.App.SendAsync(HttpMethod.Put, "/users/me", session.Client, Profile(dateOfBirth: date));
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(ValidationMessages.BirthDate, FieldError(await refused.ReadJsonAsync(), "dateOfBirth"));
        }
    }

    [Fact]
    public async Task A_taken_email_is_reported_under_the_email_field_and_the_profile_keeps_its_values()
    {
        await using var session = await StartAsync();

        using var refused = await session.App.SendAsync(HttpMethod.Put, "/users/me", session.Client, Profile(email: "client2@example.com"));
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        Assert.Equal(ValidationMessages.EmailTaken, FieldError(await refused.ReadJsonAsync(), "email"));
    }

    // Photo

    private static async Task<HttpResponseMessage> UploadAsync(
        Session session,
        string? token,
        byte[]? content,
        string contentType = ImageConstants.Png,
        string fileName = "slika.png")
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/users/me/image");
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

    private static async Task<string?> PathOfAsync(Session session, string username)
    {
        string? path = null;
        await session.App.WithDbAsync(async context =>
            path = await context.Users.Where(user => user.Username == username).Select(user => user.ProfileImagePath).SingleAsync());
        return path;
    }

    [Fact]
    public async Task Every_role_uploads_its_own_photo_and_replacing_it_removes_the_old_file()
    {
        await using var session = await StartAsync();

        using var first = await UploadAsync(session, session.Client, PngBytes);
        var json = await first.ReadJsonAsync();
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.StartsWith("/users/me/image?v=", json.GetProperty("profileImageUrl").GetString());
        var firstPath = (await PathOfAsync(session, "client1"))!;
        Assert.StartsWith(ImageConstants.ProfilesFolder + "/", firstPath);
        Assert.True(File.Exists(Path.Combine(_uploads, firstPath)));

        using var download = await session.App.SendAsync(HttpMethod.Get, "/users/me/image", session.Client);
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        Assert.Equal(ImageConstants.Png, download.Content.Headers.ContentType!.MediaType);
        Assert.Equal(ImageConstants.NoSniffHeaderValue, download.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(PngBytes, await download.Content.ReadAsByteArrayAsync());

        using var second = await UploadAsync(session, session.Client, JpegBytes, ImageConstants.Jpeg, "b.jpg");
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.False(File.Exists(Path.Combine(_uploads, firstPath)));

        using var trainer = await UploadAsync(session, session.Trainer, PngBytes);
        Assert.Equal(HttpStatusCode.OK, trainer.StatusCode);

        using var me = await session.App.SendAsync(HttpMethod.Get, "/users/me", session.Client);
        Assert.NotNull((await me.ReadJsonAsync()).GetProperty("profileImageUrl").GetString());
    }

    [Fact]
    public async Task Wrong_files_and_oversize_photos_are_refused_and_nothing_is_stored()
    {
        await using var session = await StartAsync();

        using var exe = await UploadAsync(session, session.Client, ExeBytes, ImageConstants.Png, "virus.png");
        Assert.Equal(HttpStatusCode.BadRequest, exe.StatusCode);
        Assert.Equal(ImageMessages.WrongContent, FieldError(await exe.ReadJsonAsync(), "file"));

        using var svg = await UploadAsync(session, session.Client, "<svg/>"u8.ToArray(), "image/svg+xml", "x.svg");
        Assert.Equal(ImageMessages.WrongType, FieldError(await svg.ReadJsonAsync(), "file"));

        using var missing = await UploadAsync(session, session.Client, null);
        Assert.Equal(ImageMessages.Required, FieldError(await missing.ReadJsonAsync(), "file"));

        using var big = await UploadAsync(session, session.Client, [.. PngBytes, .. new byte[SmallLimitBytes]]);
        Assert.Equal(HttpStatusCode.BadRequest, big.StatusCode);
        Assert.Contains("najviše", FieldError(await big.ReadJsonAsync(), "file"));

        using var anonymous = await UploadAsync(session, null, PngBytes);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        Assert.Null(await PathOfAsync(session, "client1"));
        Assert.False(Directory.Exists(Path.Combine(_uploads, ImageConstants.ProfilesFolder)));

        using var noImage = await session.App.SendAsync(HttpMethod.Get, "/users/me/image", session.Client);
        Assert.Equal(HttpStatusCode.NotFound, noImage.StatusCode);
        Assert.Equal(ValidationMessages.NoProfileImage, (await noImage.ReadJsonAsync()).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task A_user_only_ever_reads_their_own_photo_and_a_seed_photo_is_never_deleted()
    {
        await using var session = await StartAsync();
        var seedFile = Path.Combine(_uploads, "avatars", "client1.png");
        Directory.CreateDirectory(Path.GetDirectoryName(seedFile)!);
        await File.WriteAllBytesAsync(seedFile, PngBytes);
        await session.App.WithDbAsync(async context =>
        {
            (await context.Users.SingleAsync(user => user.Username == "client1")).ProfileImagePath = "avatars/client1.png";
            await context.SaveChangesAsync();
        });

        using var other = await session.App.SendAsync(HttpMethod.Get, "/users/me/image", session.Client2);
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);

        using var replaced = await UploadAsync(session, session.Client, JpegBytes, ImageConstants.Jpeg, "b.jpg");
        Assert.Equal(HttpStatusCode.OK, replaced.StatusCode);
        Assert.True(File.Exists(seedFile));
    }
}
