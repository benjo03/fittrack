using System.Net;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Dtos.Recommendations;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Recommender;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FitTrack.Api.Tests;

public class RecommendationEndpointTests
{
    private const string Current = ApiRoutes.Recommendations + "/current";

    private sealed record Session(TestApp App, string Client) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private static async Task<Session> StartAsync(
        Action<IServiceCollection>? configureServices = null,
        Dictionary<string, string?>? configuration = null)
    {
        var app = await TestApp.StartAsync(configuration: configuration, configureServices: configureServices);
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));
        var client = await app.RegisterAsync("client1");
        await SetProfileAsync(app, Gender.Male, new DateOnly(1995, 1, 1), 180);
        return new Session(app, client);
    }

    private static Task SetProfileAsync(TestApp app, Gender? gender, DateOnly? born, int? height) =>
        app.WithDbAsync(async context =>
        {
            var user = await context.Users.SingleAsync(item => item.Username == "client1");
            (user.Gender, user.DateOfBirth, user.HeightCm) = (gender, born, height);
            await context.SaveChangesAsync();
        });

    // Entries on consecutive days ending yesterday, losing 0.05 kg a day.
    private static async Task AddLogsAsync(TestApp app, int days)
    {
        var userId = await app.UserIdAsync("client1");
        await app.WithDbAsync(async context =>
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            context.HealthLogs.AddRange(Enumerable.Range(1, days).Select(day => new HealthLog
            {
                UserId = userId,
                Date = today.AddDays(-day),
                WeightKg = 82m + day * 0.05m,
                CaloriesKcal = 2400,
            }));
            await context.SaveChangesAsync();
        });
    }

    private static async Task AddLogAsync(TestApp app, int offsetDays)
    {
        var userId = await app.UserIdAsync("client1");
        await app.WithDbAsync(async context =>
        {
            context.HealthLogs.Add(new HealthLog
            {
                UserId = userId,
                Date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(offsetDays),
                WeightKg = 82m,
                CaloriesKcal = 2400,
            });
            await context.SaveChangesAsync();
        });
    }

    private static async Task AddWorkoutsAsync(TestApp app, WorkoutLogStatus status, params DateTime[] starts)
    {
        var userId = await app.UserIdAsync("client1");
        await app.WithDbAsync(async context =>
        {
            context.WorkoutLogs.AddRange(starts.Select(start => new WorkoutLog
            {
                UserId = userId,
                Name = "Trening",
                Status = status,
                StartedAt = start,
                CreatedAt = start,
            }));
            await context.SaveChangesAsync();
        });
    }

    private static async Task<JsonElement> GetAsync(Session session)
    {
        using var response = await session.App.SendAsync(HttpMethod.Get, Current, session.Client);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private static async Task<int> RowCountAsync(TestApp app)
    {
        var count = 0;
        await app.WithDbAsync(async context => count = await context.CalorieRecommendations.CountAsync());
        return count;
    }

    private static object Entry(int offsetDays = 0) => new
    {
        date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(offsetDays).ToString("yyyy-MM-dd"),
        weightKg = 81.5m,
        caloriesKcal = 2300,
    };

    [Theory]
    [InlineData(13, "HarrisBenedict")]
    [InlineData(14, "DataDriven")]
    public async Task The_model_takes_over_at_fourteen_days_of_data(int days, string phase)
    {
        await using var session = await StartAsync();
        await AddLogsAsync(session.App, days);

        var json = await GetAsync(session);

        Assert.Equal("Ready", json.GetProperty("status").GetString());
        Assert.Equal(phase, json.GetProperty("phase").GetString());
        Assert.Equal(days, json.GetProperty("dataPointsUsed").GetInt32());
        Assert.Equal(0, json.GetProperty("maintenanceCalories").GetInt32() % 10);
        Assert.Equal(0, json.GetProperty("recommendedCalories").GetInt32() % 10);
        Assert.InRange(json.GetProperty("explanation").GetString()!.Length, 1, FieldLengths.Explanation);
        Assert.Equal(phase == "DataDriven" ? 3 : 0, json.GetProperty("factors").GetArrayLength());
    }

    [Fact]
    public async Task The_formula_counts_the_completed_workouts_of_the_last_seven_days()
    {
        await using var session = await StartAsync();
        await AddLogsAsync(session.App, 1);
        var before = (await GetAsync(session)).GetProperty("maintenanceCalories").GetInt32();
        var userId = await session.App.UserIdAsync("client1");
        await session.App.WithDbAsync(async context =>
        {
            context.WorkoutLogs.AddRange(new[] { 1, 2, 3, 20 }.Select(daysAgo => new WorkoutLog
            {
                UserId = userId,
                Name = "Trening",
                Status = WorkoutLogStatus.Completed,
                StartedAt = DateTime.UtcNow.AddDays(-daysAgo),
                CreatedAt = DateTime.UtcNow.AddDays(-daysAgo),
            }));
            await context.SaveChangesAsync();
        });

        var after = await GetAsync(session);

        Assert.True(after.GetProperty("maintenanceCalories").GetInt32() > before);
        Assert.Contains("zadnjih 7 dana (3)", after.GetProperty("explanation").GetString());
    }

    [Theory]
    [InlineData(null, true, true, "gender")]
    [InlineData(Gender.Male, false, true, "dateOfBirth")]
    [InlineData(Gender.Male, true, false, "heightCm")]
    [InlineData((Gender)7, true, true, "gender")]
    public async Task A_missing_profile_field_is_named_and_no_row_is_written(Gender? gender, bool born, bool height, string field)
    {
        await using var session = await StartAsync();
        await AddLogsAsync(session.App, 20);
        await SetProfileAsync(session.App, gender, born ? new DateOnly(1995, 1, 1) : null, height ? 180 : null);

        var json = await GetAsync(session);

        Assert.Equal("ProfileIncomplete", json.GetProperty("status").GetString());
        Assert.Equal(field, Assert.Single(json.GetProperty("missingFields").EnumerateArray()).GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("recommendedCalories").ValueKind);
        Assert.Equal(0, await RowCountAsync(session.App));
    }

    [Fact]
    public async Task Without_any_weight_there_is_no_number_and_no_row()
    {
        await using var session = await StartAsync();

        var json = await GetAsync(session);

        Assert.Equal("NoWeight", json.GetProperty("status").GetString());
        Assert.Equal(JsonValueKind.Null, json.GetProperty("recommendedCalories").ValueKind);
        Assert.Equal(0, await RowCountAsync(session.App));
    }

    [Fact]
    public async Task A_repeated_read_adds_no_row()
    {
        await using var session = await StartAsync();
        await AddLogsAsync(session.App, 20);

        await GetAsync(session);
        await GetAsync(session);

        Assert.Equal(1, await RowCountAsync(session.App));
    }

    [Fact]
    public async Task A_health_log_and_a_goal_change_generate_a_recommendation()
    {
        await using var session = await StartAsync();

        using var created = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.HealthLogs, session.Client, Entry());
        var afterLog = await RowCountAsync(session.App);
        using var goal = await session.App.SendAsync(HttpMethod.Put, ApiRoutes.Goals + "/current", session.Client, new { goalType = "Lose" });
        var afterGoal = await RowCountAsync(session.App);

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.OK, goal.StatusCode);
        Assert.Equal(1, afterLog);
        Assert.Equal(2, afterGoal);
    }

    [Fact]
    public async Task A_failed_recommendation_does_not_block_the_save()
    {
        await using var session = await StartAsync(services => services.ConfigureDbContext<FitTrackDbContext>(
            options => options.AddInterceptors(new FailingRecommendationSave())));

        using var created = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.HealthLogs, session.Client, Entry());
        using var goal = await session.App.SendAsync(HttpMethod.Put, ApiRoutes.Goals + "/current", session.Client, new { goalType = "Gain" });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.OK, goal.StatusCode);
        await session.App.WithDbAsync(async context =>
        {
            Assert.Equal(1, await context.HealthLogs.CountAsync());
            Assert.Equal(1, await context.UserGoals.CountAsync());
        });
        Assert.Equal(2, session.App.Logs.Entries.Count(entry =>
            entry.Level == LogLevel.Error && entry.Category == typeof(RecommendationService).FullName));
    }

    [Theory]
    [InlineData(900.0)]
    [InlineData(6000.0)]
    [InlineData(double.NaN)]
    [InlineData(null)]
    public async Task An_unusable_model_answer_falls_back_to_the_formula_and_says_so(double? answer)
    {
        await using var session = await StartAsync(services => services.AddSingleton<IMaintenanceModel>(new FixedModel(answer)));
        await AddLogsAsync(session.App, 20);

        var json = await GetAsync(session);

        Assert.Equal("HarrisBenedict", json.GetProperty("phase").GetString());
        Assert.Contains(RecommenderMessages.ModelFallback, json.GetProperty("explanation").GetString());
    }

    [Fact]
    public async Task Too_few_weeks_for_a_trend_fall_back_to_the_formula()
    {
        var configuration = TestConfiguration.Valid();
        configuration["RECOMMENDER_PHASE2_MIN_DAYS"] = "3";
        await using var session = await StartAsync(configuration: configuration);
        await AddLogsAsync(session.App, 5);

        var json = await GetAsync(session);

        Assert.Equal("HarrisBenedict", json.GetProperty("phase").GetString());
        Assert.Contains(RecommenderMessages.ModelFallback, json.GetProperty("explanation").GetString());
    }

    // Phase 1 takes the latest weight into the formula, phase 2 takes the window into the model.
    [Theory]
    [InlineData(5)]
    [InlineData(20)]
    public async Task The_health_logs_of_another_user_are_not_used(int days)
    {
        await using var session = await StartAsync();
        await AddLogsAsync(session.App, days);
        var before = await GetAsync(session);
        await session.App.RegisterAsync("client2");
        var otherId = await session.App.UserIdAsync("client2");
        await session.App.WithDbAsync(async context =>
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            context.HealthLogs.AddRange(Enumerable.Range(0, 25).Select(day => new HealthLog
            {
                UserId = otherId,
                Date = today.AddDays(-day),
                WeightKg = 150m,
                CaloriesKcal = 6000,
            }));
            await context.SaveChangesAsync();
        });

        var after = await GetAsync(session);

        Assert.Equal(days, after.GetProperty("dataPointsUsed").GetInt32());
        Assert.Equal(before.GetProperty("explanation").GetString(), after.GetProperty("explanation").GetString());
        Assert.Equal(before.GetProperty("factors").GetRawText(), after.GetProperty("factors").GetRawText());
    }

    [Fact]
    public async Task The_window_is_today_and_the_twenty_nine_days_before_it()
    {
        var model = new CapturingModel();
        await using var session = await StartAsync(services => services.AddSingleton<IMaintenanceModel>(model));
        // Yesterday back to 40 days ago, then today and tomorrow.
        await AddLogsAsync(session.App, 40);
        await AddLogAsync(session.App, 0);
        await AddLogAsync(session.App, 1);
        var midnight = DateTime.UtcNow.Date;
        await AddWorkoutsAsync(session.App, WorkoutLogStatus.Completed, midnight.AddDays(-29), midnight.AddDays(-29).AddSeconds(-1));

        var json = await GetAsync(session);

        Assert.Equal(30, json.GetProperty("dataPointsUsed").GetInt32());
        Assert.Equal(7.0 / 30, model.Features!.WorkoutsPerWeek, 6);
    }

    [Theory]
    [InlineData(14, 15)]
    [InlineData(20, 21)]
    [InlineData(40, 30)]
    public async Task Workouts_are_averaged_over_the_days_the_entries_cover(int logDays, int coveredDays)
    {
        var model = new CapturingModel();
        await using var session = await StartAsync(services => services.AddSingleton<IMaintenanceModel>(model));
        await AddLogsAsync(session.App, logDays);
        var midnight = DateTime.UtcNow.Date;
        // Three inside the covered days and one before them.
        await AddWorkoutsAsync(
            session.App,
            WorkoutLogStatus.Completed,
            midnight.AddDays(-1),
            midnight.AddDays(-5),
            midnight.AddDays(1 - coveredDays),
            midnight.AddDays(1 - coveredDays).AddSeconds(-1));

        await GetAsync(session);

        Assert.Equal(3 * 7.0 / coveredDays, model.Features!.WorkoutsPerWeek, 6);
    }

    [Theory]
    [InlineData(WorkoutLogStatus.InProgress)]
    [InlineData(WorkoutLogStatus.Discarded)]
    public async Task Only_completed_workouts_count_in_both_phases(WorkoutLogStatus status)
    {
        var model = new CapturingModel();
        await using var session = await StartAsync(services => services.AddSingleton<IMaintenanceModel>(model));
        await AddWorkoutsAsync(session.App, status, DateTime.UtcNow.AddDays(-1), DateTime.UtcNow.AddDays(-2));
        await AddLogsAsync(session.App, 1);
        var formula = await GetAsync(session);
        await session.App.WithDbAsync(async context =>
        {
            context.HealthLogs.RemoveRange(context.HealthLogs);
            await context.SaveChangesAsync();
        });
        await AddLogsAsync(session.App, 20);

        await GetAsync(session);

        Assert.Contains("zadnjih 7 dana (0)", formula.GetProperty("explanation").GetString());
        Assert.Equal(0, model.Features!.WorkoutsPerWeek);
    }

    [Fact]
    public async Task A_refused_save_does_not_generate_a_recommendation()
    {
        var spy = new CountingRecommendations();
        await using var session = await StartAsync(services => services.AddSingleton<IRecommendationService>(spy));

        using var created = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.HealthLogs, session.Client, Entry());
        using var duplicate = await session.App.SendAsync(HttpMethod.Post, ApiRoutes.HealthLogs, session.Client, Entry());
        using var goal = await session.App.SendAsync(HttpMethod.Put, ApiRoutes.Goals + "/current", session.Client, new
        {
            goalType = "Lose",
            targetWeightKg = 90,
            targetDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(60).ToString("yyyy-MM-dd"),
        });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.False(goal.IsSuccessStatusCode);
        Assert.Equal(1, spy.Refreshes);
    }

    [Fact]
    public async Task A_change_of_the_recommended_calories_alone_adds_a_row()
    {
        await using var session = await StartAsync();
        await AddLogsAsync(session.App, 20);
        await GetAsync(session);
        await session.App.WithDbAsync(async context =>
        {
            (await context.CalorieRecommendations.SingleAsync()).RecommendedCalories += 10;
            await context.SaveChangesAsync();
        });

        await GetAsync(session);

        Assert.Equal(2, await RowCountAsync(session.App));
    }

    [Fact]
    public async Task Only_a_client_reads_a_recommendation()
    {
        await using var session = await StartAsync();
        var trainer = await session.App.RegisterAsync("trainer1", "trainer");

        using var anonymous = await session.App.SendAsync(HttpMethod.Get, Current, null);
        using var forbidden = await session.App.SendAsync(HttpMethod.Get, Current, trainer);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
    }

    [Fact]
    public async Task The_seed_gives_the_main_client_enough_days_once()
    {
        await using var app = await TestApp.StartAsync();
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));
        var client = await app.RegisterAsync(HealthLogSeeder.Username);
        await app.WithDbAsync(async context =>
        {
            await HealthLogSeeder.SeedAsync(context, CancellationToken.None);
            await HealthLogSeeder.SeedAsync(context, CancellationToken.None);
            var user = await context.Users.SingleAsync(item => item.Username == HealthLogSeeder.Username);
            (user.Gender, user.DateOfBirth, user.HeightCm) = (Gender.Male, new DateOnly(1998, 4, 21), 180);
            await context.SaveChangesAsync();
            Assert.Equal(HealthLogSeeder.Days, await context.HealthLogs.CountAsync());
        });

        using var response = await app.SendAsync(HttpMethod.Get, Current, client);

        Assert.Equal("DataDriven", (await response.ReadJsonAsync()).GetProperty("phase").GetString());
    }

    private sealed class FixedModel(double? maintenance) : IMaintenanceModel
    {
        public void EnsureReady()
        {
        }

        public MaintenanceEstimate Predict(RecommenderFeatures features) =>
            maintenance is { } value
                ? new MaintenanceEstimate(value, value, new Dictionary<RecommenderFeature, double>())
                : throw new InvalidOperationException("no model");
    }

    private sealed class CapturingModel : IMaintenanceModel
    {
        public RecommenderFeatures? Features { get; private set; }

        public void EnsureReady()
        {
        }

        public MaintenanceEstimate Predict(RecommenderFeatures features)
        {
            Features = features;
            return new MaintenanceEstimate(2500, 2500, new Dictionary<RecommenderFeature, double>());
        }
    }

    private sealed class CountingRecommendations : IRecommendationService
    {
        public int Refreshes { get; private set; }

        public Task<RecommendationResponse> GetCurrentAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task RefreshAsync(CancellationToken cancellationToken)
        {
            Refreshes++;
            return Task.CompletedTask;
        }
    }

    private sealed class FailingRecommendationSave : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default) =>
            eventData.Context!.ChangeTracker.Entries<CalorieRecommendation>().Any(entry => entry.State == EntityState.Added)
                ? throw new DbUpdateException("recommendation table is unavailable")
                : ValueTask.FromResult(result);
    }
}
