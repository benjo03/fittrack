using System.Net;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Tests;

public sealed class ProgressTests
{
    private static readonly string Weight = $"{ApiRoutes.Progress}/weight";
    private static readonly string Volume = $"{ApiRoutes.Progress}/volume";
    private static readonly string Records = $"{ApiRoutes.Progress}/records";

    private sealed record Session(
        TestApp App, string Client, string Client2, string Trainer, int ClientId, int Client2Id, int PressId, int PullUpId)
        : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static DateOnly ThisMonday => Today.AddDays(-(((int)Today.DayOfWeek + 6) % 7));

    private static DateTime At(DateOnly day, int hour, int minute = 0) =>
        day.ToDateTime(new TimeOnly(hour, minute), DateTimeKind.Utc);

    private static async Task<Session> StartAsync()
    {
        var app = await TestApp.StartAsync();
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));
        var client = await app.RegisterAsync("client1");
        var client2 = await app.RegisterAsync("client2");
        var trainer = await app.RegisterAsync("trainer1", "trainer");

        int clientId = 0, client2Id = 0, pressId = 0, pullUpId = 0;
        await app.WithDbAsync(async context =>
        {
            clientId = (await context.Users.SingleAsync(user => user.Username == "client1")).Id;
            client2Id = (await context.Users.SingleAsync(user => user.Username == "client2")).Id;
            var chest = new MuscleGroup { Name = "Grudi" };
            var back = new MuscleGroup { Name = "Leđa" };
            var equipment = new EquipmentType { Name = "Šipka" };
            context.AddRange(chest, back, equipment);
            await context.SaveChangesAsync();
            var press = new Exercise { Name = "Potisak", MuscleGroupId = chest.Id, EquipmentTypeId = equipment.Id };
            var pullUp = new Exercise { Name = "Zgib", MuscleGroupId = back.Id, EquipmentTypeId = equipment.Id };
            context.Exercises.AddRange(press, pullUp);
            await context.SaveChangesAsync();
            pressId = press.Id;
            pullUpId = pullUp.Id;
        });

        return new Session(app, client, client2, trainer, clientId, client2Id, pressId, pullUpId);
    }

    private static WorkoutSet Done(decimal weight, int reps, SetType type = SetType.Normal) => new()
    {
        SetType = type,
        WeightKg = weight,
        Reps = reps,
        CompletedAt = DateTime.UtcNow,
    };

    private static Task LogAsync(
        Session session,
        DateTime startedAt,
        int exerciseId,
        WorkoutSet[] sets,
        WorkoutLogStatus status = WorkoutLogStatus.Completed,
        int? userId = null) =>
        session.App.WithDbAsync(async context =>
        {
            for (var order = 0; order < sets.Length; order++)
            {
                sets[order].Order = order;
            }

            context.WorkoutLogs.Add(new WorkoutLog
            {
                UserId = userId ?? session.ClientId,
                Name = "Trening",
                Status = status,
                StartedAt = startedAt,
                CreatedAt = startedAt,
                Exercises = [new WorkoutLogExercise { ExerciseId = exerciseId, Sets = sets.ToList() }],
            });
            await context.SaveChangesAsync();
        });

    private static Task WeighAsync(Session session, int daysAgo, decimal weight, int? userId = null) =>
        session.App.WithDbAsync(async context =>
        {
            context.HealthLogs.Add(new HealthLog
            {
                UserId = userId ?? session.ClientId,
                Date = Today.AddDays(-daysAgo),
                WeightKg = weight,
                CaloriesKcal = 2200,
            });
            await context.SaveChangesAsync();
        });

    private static Task SetGoalAsync(Session session, GoalType type, decimal? weight, DateOnly? date, bool current = true) =>
        session.App.WithDbAsync(async context =>
        {
            context.UserGoals.Add(new UserGoal
            {
                UserId = session.ClientId,
                GoalType = type,
                IsCurrent = current,
                CreatedAt = DateTime.UtcNow,
                TargetWeightKg = weight,
                TargetDate = date,
            });
            await context.SaveChangesAsync();
        });

    private static async Task<JsonElement> ReadAsync(Session session, string path, string? token = null)
    {
        var response = await session.App.SendAsync(HttpMethod.Get, path, token ?? session.Client, null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private static decimal[] Weights(JsonElement progress) =>
        progress.GetProperty("points").EnumerateArray().Select(point => point.GetProperty("weightKg").GetDecimal()).ToArray();

    private static (string Name, decimal Volume)[] Groups(JsonElement week) =>
        week.GetProperty("muscleGroups").EnumerateArray()
            .Select(group => (group.GetProperty("muscleGroupName").GetString()!, group.GetProperty("volumeKg").GetDecimal()))
            .ToArray();

    // ---------- weight ----------

    [Fact]
    public async Task Weight_is_oldest_first_inside_the_period_and_only_the_callers()
    {
        await using var session = await StartAsync();
        await WeighAsync(session, 0, 80m);
        await WeighAsync(session, 27, 82.5m);
        await WeighAsync(session, 28, 90m);
        await WeighAsync(session, 1, 99m, session.Client2Id);

        var progress = await ReadAsync(session, $"{Weight}?weeks=4");

        Assert.Equal([82.5m, 80m], Weights(progress));
        Assert.Equal([90m, 82.5m, 80m], Weights(await ReadAsync(session, Weight)));
    }

    [Fact]
    public async Task Weight_carries_the_target_of_the_current_goal()
    {
        await using var session = await StartAsync();
        var date = Today.AddDays(60);
        await SetGoalAsync(session, GoalType.Lose, 70m, Today.AddDays(10), current: false);
        await SetGoalAsync(session, GoalType.Lose, 75.5m, date);

        var progress = await ReadAsync(session, Weight);

        Assert.Equal(75.5m, progress.GetProperty("targetWeightKg").GetDecimal());
        Assert.Equal(date.ToString("yyyy-MM-dd"), progress.GetProperty("targetDate").GetString());
    }

    [Fact]
    public async Task Weight_of_a_goal_without_a_target_has_no_target()
    {
        await using var session = await StartAsync();
        await SetGoalAsync(session, GoalType.Maintain, null, null);

        var progress = await ReadAsync(session, Weight);

        Assert.Equal(JsonValueKind.Null, progress.GetProperty("targetWeightKg").ValueKind);
        Assert.Equal(JsonValueKind.Null, progress.GetProperty("targetDate").ValueKind);
    }

    [Fact]
    public async Task Weight_without_a_goal_has_no_target()
    {
        await using var session = await StartAsync();

        var progress = await ReadAsync(session, Weight);

        Assert.Empty(Weights(progress));
        Assert.Equal(JsonValueKind.Null, progress.GetProperty("targetWeightKg").ValueKind);
        Assert.Equal(JsonValueKind.Null, progress.GetProperty("targetDate").ValueKind);
    }

    [Theory]
    [InlineData("weight")]
    [InlineData("volume")]
    public async Task A_period_other_than_4_12_or_26_weeks_is_refused(string chart)
    {
        await using var session = await StartAsync();

        foreach (var weeks in new[] { 0, 5, 27 })
        {
            var response = await session.App.SendAsync(
                HttpMethod.Get, $"{ApiRoutes.Progress}/{chart}?weeks={weeks}", session.Client, null);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var errors = (await response.ReadJsonAsync()).GetProperty("errors");
            Assert.Equal(ProgressMessages.Weeks, errors.GetProperty(ProgressMessages.WeeksField)[0].GetString());
        }
    }

    // ---------- volume ----------

    [Fact]
    public async Task Volume_is_summed_per_week_and_muscle_group_with_weeks_starting_on_monday()
    {
        await using var session = await StartAsync();
        var sunday = ThisMonday.AddDays(-1);
        await LogAsync(session, At(ThisMonday.AddDays(-7), 0), session.PressId, [Done(50m, 10)]);
        await LogAsync(session, At(sunday, 23, 59), session.PressId, [Done(20m, 5)]);
        await LogAsync(session, At(ThisMonday, 0), session.PressId, [Done(100m, 1)]);
        await LogAsync(session, At(ThisMonday, 0, 1), session.PullUpId, [Done(10m, 30)]);

        var weeks = (await ReadAsync(session, $"{Volume}?weeks=4")).GetProperty("weeks").EnumerateArray().ToArray();

        Assert.Equal(4, weeks.Length);
        Assert.Equal(ThisMonday.AddDays(-21).ToString("yyyy-MM-dd"), weeks[0].GetProperty("weekStart").GetString());
        Assert.Empty(Groups(weeks[0]));
        Assert.Equal([("Grudi", 600m)], Groups(weeks[2]));
        Assert.Equal([("Leđa", 300m), ("Grudi", 100m)], Groups(weeks[3]));
    }

    [Fact]
    public async Task Volume_leaves_out_unfinished_sets_marked_warm_ups_and_other_workouts()
    {
        await using var session = await StartAsync();
        var now = At(ThisMonday, 10);
        var unfinished = Done(500m, 5);
        unfinished.CompletedAt = null;
        await LogAsync(session, now, session.PressId, [Done(60m, 10), unfinished, Done(40m, 10, SetType.WarmUp)]);
        await LogAsync(session, now, session.PressId, [Done(200m, 10)], WorkoutLogStatus.Discarded);
        await LogAsync(session, now, session.PressId, [Done(200m, 10)], WorkoutLogStatus.InProgress);
        await LogAsync(session, now, session.PressId, [Done(200m, 10)], userId: session.Client2Id);
        await LogAsync(session, At(ThisMonday.AddDays(-28), 23, 59), session.PressId, [Done(200m, 10)]);

        var weeks = (await ReadAsync(session, $"{Volume}?weeks=4")).GetProperty("weeks").EnumerateArray().ToArray();

        Assert.Equal([("Grudi", 600m)], Groups(weeks[3]));
        Assert.All(weeks.Take(3), week => Assert.Empty(Groups(week)));
    }

    // ---------- records ----------

    [Fact]
    public async Task Records_take_each_best_value_from_any_counted_set()
    {
        await using var session = await StartAsync();
        var unfinished = Done(500m, 50);
        unfinished.CompletedAt = null;
        await LogAsync(session, At(Today.AddDays(-400), 10), session.PressId, [Done(100m, 1), Done(40m, 20)]);
        await LogAsync(
            session, At(Today.AddDays(-2), 10), session.PressId,
            [Done(80m, 12), unfinished, Done(300m, 40, SetType.WarmUp)]);
        await LogAsync(session, At(Today, 1), session.PressId, [Done(400m, 30)], WorkoutLogStatus.Discarded);
        await LogAsync(session, At(Today, 2), session.PullUpId, [Done(0m, 9), Done(0m, 7)]);
        await LogAsync(session, At(Today, 3), session.PullUpId, [Done(90m, 9)], userId: session.Client2Id);

        var records = await ReadAsync(session, Records);

        Assert.Equal(2, records.GetProperty("totalCount").GetInt32());
        var items = records.GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal("Potisak", items[0].GetProperty("exerciseName").GetString());
        Assert.Equal("Grudi", items[0].GetProperty("muscleGroupName").GetString());
        Assert.Equal(100m, items[0].GetProperty("maxWeightKg").GetDecimal());
        Assert.Equal(20, items[0].GetProperty("maxReps").GetInt32());
        Assert.Equal(960m, items[0].GetProperty("bestSetVolumeKg").GetDecimal());
        Assert.Equal("Zgib", items[1].GetProperty("exerciseName").GetString());
        Assert.Equal(0m, items[1].GetProperty("maxWeightKg").GetDecimal());
        Assert.Equal(9, items[1].GetProperty("maxReps").GetInt32());
    }

    private static WorkoutSet DoneSides(decimal weight, int left, int right) => new()
    {
        WeightKg = weight,
        IsUnilateral = true,
        RepsLeft = left,
        RepsRight = right,
        CompletedAt = DateTime.UtcNow,
    };

    [Fact]
    public async Task Weekly_volume_counts_both_sides_of_unilateral_sets()
    {
        await using var session = await StartAsync();
        await LogAsync(session, At(ThisMonday, 1), session.PressId, [Done(20m, 10), DoneSides(20m, 8, 7)]);
        await LogAsync(session, At(ThisMonday, 2), session.PullUpId, [DoneSides(10m, 6, 9)]);

        var weeks = (await ReadAsync(session, $"{Volume}?weeks=4")).GetProperty("weeks").EnumerateArray().ToArray();

        Assert.Equal([("Grudi", 500m), ("Leđa", 150m)], Groups(weeks[3]));
    }

    [Fact]
    public async Task Records_take_the_higher_side_of_a_unilateral_set_and_never_the_sum()
    {
        await using var session = await StartAsync();
        await LogAsync(session, At(Today, 1), session.PressId, [Done(20m, 10), DoneSides(30m, 8, 12)]);
        await LogAsync(session, At(Today, 2), session.PullUpId, [DoneSides(20m, 8, 7)]);

        var records = await ReadAsync(session, Records);

        Assert.Equal(2, records.GetProperty("totalCount").GetInt32());
        var items = records.GetProperty("items").EnumerateArray()
            .Select(item => (
                item.GetProperty("maxWeightKg").GetDecimal(),
                item.GetProperty("maxReps").GetInt32(),
                item.GetProperty("bestSetVolumeKg").GetDecimal()))
            .ToArray();
        Assert.Equal([(30m, 12, 360m), (20m, 8, 160m)], items);
    }

    [Fact]
    public async Task Records_are_paged_with_a_capped_page_size()
    {
        await using var session = await StartAsync();
        await LogAsync(session, At(Today, 1), session.PressId, [Done(60m, 5)]);
        await LogAsync(session, At(Today, 2), session.PullUpId, [Done(0m, 5)]);

        var second = await ReadAsync(session, $"{Records}?page=2&pageSize=1");
        var capped = await ReadAsync(session, $"{Records}?pageSize=1000");

        Assert.Equal("Zgib", Assert.Single(second.GetProperty("items").EnumerateArray()).GetProperty("exerciseName").GetString());
        Assert.Equal(2, second.GetProperty("totalCount").GetInt32());
        Assert.Equal(PagingConstants.MaxPageSize, capped.GetProperty("pageSize").GetInt32());
    }

    // ---------- access ----------

    [Theory]
    [InlineData("weight")]
    [InlineData("volume")]
    [InlineData("records")]
    public async Task Only_a_signed_in_client_reads_progress(string chart)
    {
        await using var session = await StartAsync();
        var path = $"{ApiRoutes.Progress}/{chart}";

        var anonymous = await session.App.SendAsync(HttpMethod.Get, path, null, null);
        var trainer = await session.App.SendAsync(HttpMethod.Get, path, session.Trainer, null);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, trainer.StatusCode);
    }
}
