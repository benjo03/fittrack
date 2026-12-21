using System.Net;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Workouts;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Tests;

public sealed class WorkoutHistoryTests
{
    private static readonly TimeZoneInfo Zagreb = TimeZoneInfo.FindSystemTimeZoneById("Europe/Zagreb");

    private sealed record Session(TestApp App, string Client, string Client2, string Trainer, int ClientId, int Client2Id, int ExerciseId, int SecondExerciseId)
        : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private static async Task<Session> StartAsync()
    {
        var app = await TestApp.StartAsync();
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));
        var client = await app.RegisterAsync("client1");
        var client2 = await app.RegisterAsync("client2");
        var trainer = await app.RegisterAsync("trainer1", "trainer");

        int clientId = 0, client2Id = 0, exerciseId = 0, secondId = 0;
        await app.WithDbAsync(async context =>
        {
            clientId = (await context.Users.SingleAsync(user => user.Username == "client1")).Id;
            client2Id = (await context.Users.SingleAsync(user => user.Username == "client2")).Id;
            var muscle = new MuscleGroup { Name = "Grudi" };
            var equipment = new EquipmentType { Name = "Šipka" };
            context.AddRange(muscle, equipment);
            await context.SaveChangesAsync();
            var first = new Exercise { Name = "Potisak", MuscleGroupId = muscle.Id, EquipmentTypeId = equipment.Id };
            var second = new Exercise { Name = "Zgib", MuscleGroupId = muscle.Id, EquipmentTypeId = equipment.Id };
            context.Exercises.AddRange(first, second);
            await context.SaveChangesAsync();
            exerciseId = first.Id;
            secondId = second.Id;
        });

        return new Session(app, client, client2, trainer, clientId, client2Id, exerciseId, secondId);
    }

    private static WorkoutSet Done(decimal weight, int reps, SetType type = SetType.Normal, int order = 0) => new()
    {
        Order = order,
        SetType = type,
        WeightKg = weight,
        Reps = reps,
        CompletedAt = DateTime.UtcNow,
    };

    // Inserts a workout straight into the database, so its start time is exactly what a test needs.
    private static async Task<int> InsertAsync(
        Session session,
        DateTime startedAt,
        WorkoutLogStatus status = WorkoutLogStatus.Completed,
        int? userId = null,
        string name = "Trening A",
        params WorkoutSet[] sets)
    {
        var id = 0;
        await session.App.WithDbAsync(async context =>
        {
            var log = new WorkoutLog
            {
                UserId = userId ?? session.ClientId,
                Name = name,
                Status = status,
                StartedAt = startedAt,
                EndedAt = status == WorkoutLogStatus.InProgress ? null : startedAt.AddHours(1),
                CreatedAt = startedAt,
                Exercises =
                [
                    new WorkoutLogExercise { ExerciseId = session.ExerciseId, Order = 0, Sets = sets.ToList() },
                    new WorkoutLogExercise { ExerciseId = session.SecondExerciseId, Order = 1 },
                ],
            };
            context.WorkoutLogs.Add(log);
            await context.SaveChangesAsync();
            id = log.Id;
        });
        return id;
    }

    private static Task<HttpResponseMessage> GetAsync(Session session, string path, string? token = null) =>
        session.App.SendAsync(HttpMethod.Get, path, token ?? session.Client, null);

    private static string Query(DateTime? from, DateTime? to, string extra = "")
    {
        var parts = new List<string>();
        if (from is { } start)
        {
            parts.Add($"from={Uri.EscapeDataString(start.ToString("O"))}");
        }

        if (to is { } end)
        {
            parts.Add($"to={Uri.EscapeDataString(end.ToString("O"))}");
        }

        if (extra.Length > 0)
        {
            parts.Add(extra);
        }

        return $"{ApiRoutes.Workouts}/history?{string.Join('&', parts)}";
    }

    // What the app sends for the chosen local days: the start of the first day and the start of the day after the last.
    private static (DateTime From, DateTime To) LocalDays(DateTime firstDay, DateTime lastDay) =>
        (TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(firstDay.Date, DateTimeKind.Unspecified), Zagreb),
         TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(lastDay.Date.AddDays(1), DateTimeKind.Unspecified), Zagreb));

    private static async Task<JsonElement[]> NamesAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.ReadJsonAsync()).GetProperty("items").EnumerateArray().ToArray();
    }

    private static async Task<T> ReadDbAsync<T>(Session session, Func<FitTrackDbContext, Task<T>> read)
    {
        T result = default!;
        await session.App.WithDbAsync(async context => result = await read(context));
        return result;
    }

    // ---------- volume ----------

    [Fact]
    public void Volume_counts_completed_non_warm_up_sets_as_weight_times_reps()
    {
        var sets = new[]
        {
            Done(100m, 5),
            Done(60m, 10, SetType.WarmUp),
            new WorkoutSet { SetType = SetType.Normal, WeightKg = 80m, Reps = 10 },
            new WorkoutSet { SetType = SetType.Normal, WeightKg = 80m, Reps = null, CompletedAt = DateTime.UtcNow },
            Done(22.5m, 4),
        };

        Assert.Equal(590m, WorkoutVolume.Of(sets));
        Assert.Equal(0m, WorkoutVolume.Of(sets[1]));
        Assert.Equal(0m, WorkoutVolume.Of([]));
    }

    // ---------- list ----------

    [Fact]
    public async Task The_history_lists_only_completed_workouts_of_the_caller_newest_first_with_totals()
    {
        await using var session = await StartAsync();
        var now = DateTime.UtcNow;
        await InsertAsync(session, now.AddDays(-3), name: "Stari", sets: [Done(100m, 5)]);
        await InsertAsync(session, now.AddDays(-1), name: "Novi", sets:
            [Done(50m, 10), Done(40m, 10, SetType.WarmUp, 1), new WorkoutSet { Order = 2, WeightKg = 90m, Reps = 3 }]);
        await InsertAsync(session, now.AddHours(-5), WorkoutLogStatus.Discarded, name: "Odbačen", sets: [Done(10m, 10)]);
        await InsertAsync(session, now.AddHours(-2), WorkoutLogStatus.InProgress, name: "U toku", sets: [Done(10m, 10)]);
        await InsertAsync(session, now.AddHours(-1), userId: session.Client2Id, name: "Tuđi", sets: [Done(10m, 10)]);

        using var response = await GetAsync(session, $"{ApiRoutes.Workouts}/history");
        var json = await response.ReadJsonAsync();
        var items = json.GetProperty("items").EnumerateArray().ToArray();

        Assert.Equal(2, json.GetProperty("totalCount").GetInt32());
        Assert.Equal(["Novi", "Stari"], items.Select(item => item.GetProperty("name").GetString()));
        Assert.Equal(500m, items[0].GetProperty("volumeKg").GetDecimal());
        Assert.Equal(2, items[0].GetProperty("exerciseCount").GetInt32());
        Assert.Equal(2, items[0].GetProperty("completedSetCount").GetInt32());
        Assert.Equal(500m, items[1].GetProperty("volumeKg").GetDecimal());
        Assert.Equal(1, items[1].GetProperty("completedSetCount").GetInt32());
    }

    [Fact]
    public async Task The_history_is_paged_and_the_page_size_is_capped()
    {
        await using var session = await StartAsync();
        var now = DateTime.UtcNow;
        for (var i = 0; i < 5; i++)
        {
            await InsertAsync(session, now.AddDays(-i), name: $"Trening {i}", sets: [Done(10m, 10)]);
        }

        using var first = await GetAsync(session, $"{ApiRoutes.Workouts}/history?page=1&pageSize=2");
        var firstJson = await first.ReadJsonAsync();
        Assert.Equal(5, firstJson.GetProperty("totalCount").GetInt32());
        Assert.Equal(["Trening 0", "Trening 1"], firstJson.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("name").GetString()));

        using var third = await GetAsync(session, $"{ApiRoutes.Workouts}/history?page=3&pageSize=2");
        Assert.Equal(["Trening 4"], (await third.ReadJsonAsync()).GetProperty("items").EnumerateArray().Select(item => item.GetProperty("name").GetString()));

        using var capped = await GetAsync(session, $"{ApiRoutes.Workouts}/history?pageSize=1000");
        Assert.Equal(PagingConstants.MaxPageSize, (await capped.ReadJsonAsync()).GetProperty("pageSize").GetInt32());
    }

    [Fact]
    public async Task The_last_chosen_day_is_included_whole_around_local_midnight()
    {
        await using var session = await StartAsync();
        // 15 June 2026 in Zagreb is UTC+2, so the local day starts at 22:00 UTC the day before.
        var dayStart = new DateTime(2026, 6, 14, 22, 0, 0, DateTimeKind.Utc);
        await InsertAsync(session, dayStart.AddSeconds(-1), name: "Prije ponoći", sets: [Done(10m, 10)]);
        await InsertAsync(session, dayStart, name: "Tačno ponoć", sets: [Done(10m, 10)]);
        await InsertAsync(session, dayStart.AddDays(1).AddSeconds(-1), name: "Zadnja sekunda", sets: [Done(10m, 10)]);
        await InsertAsync(session, dayStart.AddDays(1), name: "Sljedeći dan", sets: [Done(10m, 10)]);

        var (from, to) = LocalDays(new DateTime(2026, 6, 15), new DateTime(2026, 6, 15));
        Assert.Equal(dayStart, from);
        using var response = await GetAsync(session, Query(from, to));
        var names = (await NamesAsync(response)).Select(item => item.GetProperty("name").GetString()).ToList();
        Assert.Equal(["Zadnja sekunda", "Tačno ponoć"], names);

        var (twoFrom, twoTo) = LocalDays(new DateTime(2026, 6, 15), new DateTime(2026, 6, 16));
        using var two = await GetAsync(session, Query(twoFrom, twoTo));
        Assert.Equal(3, (await NamesAsync(two)).Length);

        using var onlyFrom = await GetAsync(session, Query(from, null));
        Assert.Equal(3, (await NamesAsync(onlyFrom)).Length);
        using var onlyTo = await GetAsync(session, Query(null, to));
        Assert.Equal(3, (await NamesAsync(onlyTo)).Length);
    }

    [Fact]
    public async Task The_last_chosen_day_is_included_whole_on_a_day_with_a_clock_change()
    {
        await using var session = await StartAsync();
        // 29 March 2026: Zagreb moves from UTC+1 to UTC+2 at 02:00, the day has 23 hours.
        var (from, to) = LocalDays(new DateTime(2026, 3, 29), new DateTime(2026, 3, 29));
        Assert.Equal(TimeSpan.FromHours(23), to - from);
        await InsertAsync(session, from.AddSeconds(-1), name: "Prije", sets: [Done(10m, 10)]);
        await InsertAsync(session, from, name: "Početak", sets: [Done(10m, 10)]);
        await InsertAsync(session, to.AddSeconds(-1), name: "Kraj", sets: [Done(10m, 10)]);
        await InsertAsync(session, to, name: "Poslije", sets: [Done(10m, 10)]);

        using var response = await GetAsync(session, Query(from, to));
        Assert.Equal(["Kraj", "Početak"], (await NamesAsync(response)).Select(item => item.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task A_range_that_ends_before_it_starts_is_refused_with_a_message_under_to()
    {
        await using var session = await StartAsync();
        var (from, to) = LocalDays(new DateTime(2026, 6, 20), new DateTime(2026, 6, 20));

        async Task AssertRefusedAsync(DateTime start, DateTime end)
        {
            using var response = await GetAsync(session, Query(start, end));
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(
                WorkoutMessages.HistoryRange,
                (await response.ReadJsonAsync()).GetProperty("errors").GetProperty("to")[0].GetString());
        }

        await AssertRefusedAsync(to, from);
        await AssertRefusedAsync(from, from);

        using var ok = await GetAsync(session, Query(from, to));
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
    }

    [Fact]
    public async Task Only_clients_read_the_history()
    {
        await using var session = await StartAsync();

        using var trainer = await GetAsync(session, $"{ApiRoutes.Workouts}/history", session.Trainer);
        Assert.Equal(HttpStatusCode.Forbidden, trainer.StatusCode);
        using var anonymous = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Workouts}/history", null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    // ---------- details ----------

    [Fact]
    public async Task Details_show_a_completed_workout_only_to_its_owner()
    {
        await using var session = await StartAsync();
        var now = DateTime.UtcNow;
        var done = await InsertAsync(session, now.AddDays(-1), sets: [Done(50m, 10), Done(30m, 10, SetType.WarmUp, 1)]);
        var discarded = await InsertAsync(session, now.AddDays(-2), WorkoutLogStatus.Discarded, sets: [Done(10m, 10)]);
        var active = await InsertAsync(session, now.AddHours(-1), WorkoutLogStatus.InProgress, sets: [Done(10m, 10)]);

        using var own = await GetAsync(session, $"{ApiRoutes.Workouts}/{done}");
        var json = await own.ReadJsonAsync();
        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal("Completed", json.GetProperty("status").GetString());
        Assert.Equal(500m, json.GetProperty("volumeKg").GetDecimal());
        Assert.Equal(2, json.GetProperty("exercises").GetArrayLength());

        using var other = await GetAsync(session, $"{ApiRoutes.Workouts}/{done}", session.Client2);
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
        using var discardedResponse = await GetAsync(session, $"{ApiRoutes.Workouts}/{discarded}");
        Assert.Equal(HttpStatusCode.NotFound, discardedResponse.StatusCode);
        using var activeResponse = await GetAsync(session, $"{ApiRoutes.Workouts}/{active}");
        Assert.Equal(HttpStatusCode.NotFound, activeResponse.StatusCode);
        using var trainer = await GetAsync(session, $"{ApiRoutes.Workouts}/{done}", session.Trainer);
        Assert.Equal(HttpStatusCode.Forbidden, trainer.StatusCode);
    }

    // ---------- editing finished sets ----------

    private static async Task<(int ExerciseId, int[] SetIds)> IdsAsync(Session session, int workoutId)
    {
        using var response = await GetAsync(session, $"{ApiRoutes.Workouts}/{workoutId}");
        var exercise = (await response.ReadJsonAsync()).GetProperty("exercises")[0];
        return (exercise.GetProperty("id").GetInt32(), exercise.GetProperty("sets").EnumerateArray().Select(set => set.GetProperty("id").GetInt32()).ToArray());
    }

    private static object SetBody(string type, decimal weight, int reps, int? rir = 1) =>
        new { setType = type, weightKg = weight, reps, rir };

    private static async Task<decimal> HistoryVolumeAsync(Session session, int workoutId)
    {
        using var response = await GetAsync(session, $"{ApiRoutes.Workouts}/history");
        return (await NamesAsync(response)).Single(item => item.GetProperty("id").GetInt32() == workoutId).GetProperty("volumeKg").GetDecimal();
    }

    [Fact]
    public async Task Editing_a_finished_set_updates_the_totals_and_keeps_the_completion_time()
    {
        await using var session = await StartAsync();
        var id = await InsertAsync(session, DateTime.UtcNow.AddDays(-1), sets: [Done(100m, 5), Done(60m, 10, order: 1)]);
        var (exerciseId, setIds) = await IdsAsync(session, id);
        var completedBefore = await ReadDbAsync(session, context => context.WorkoutSets.Where(set => set.Id == setIds[0]).Select(set => set.CompletedAt).SingleAsync());
        Assert.Equal(1100m, await HistoryVolumeAsync(session, id));

        // Weight and reps change the totals.
        using var edited = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}/sets/{setIds[0]}", session.Client, SetBody("Normal", 110m, 5));
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.Equal(1150m, (await edited.ReadJsonAsync()).GetProperty("volumeKg").GetDecimal());
        Assert.Equal(1150m, await HistoryVolumeAsync(session, id));

        // Turning a set into a warm-up removes it from the totals, turning it back adds it again.
        using var warmUp = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}/sets/{setIds[0]}", session.Client, SetBody("WarmUp", 110m, 5));
        Assert.Equal(HttpStatusCode.OK, warmUp.StatusCode);
        Assert.Equal(600m, await HistoryVolumeAsync(session, id));
        using var normal = await session.App.SendAsync(HttpMethod.Put, $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}/sets/{setIds[0]}", session.Client, SetBody("Normal", 110m, 5));
        Assert.Equal(HttpStatusCode.OK, normal.StatusCode);
        Assert.Equal(1150m, await HistoryVolumeAsync(session, id));

        var completedAfter = await ReadDbAsync(session, context => context.WorkoutSets.Where(set => set.Id == setIds[0]).Select(set => set.CompletedAt).SingleAsync());
        Assert.Equal(completedBefore, completedAfter);
        await session.App.WithDbAsync(async context =>
            Assert.Equal(WorkoutLogStatus.Completed, (await context.WorkoutLogs.SingleAsync(log => log.Id == id)).Status));
    }

    [Fact]
    public async Task A_finished_set_edit_is_validated_and_belongs_to_the_owner()
    {
        await using var session = await StartAsync();
        var id = await InsertAsync(session, DateTime.UtcNow.AddDays(-1), sets: [Done(100m, 5)]);
        var (exerciseId, setIds) = await IdsAsync(session, id);
        var path = $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}/sets/{setIds[0]}";

        using var invalid = await session.App.SendAsync(HttpMethod.Put, path, session.Client, SetBody("Normal", 100m, 0));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(WorkoutMessages.Reps, (await invalid.ReadJsonAsync()).GetProperty("errors").GetProperty("reps")[0].GetString());

        using var other = await session.App.SendAsync(HttpMethod.Put, path, session.Client2, SetBody("Normal", 100m, 5));
        Assert.Equal(HttpStatusCode.NotFound, other.StatusCode);
        using var otherDelete = await session.App.SendAsync(HttpMethod.Delete, path, session.Client2);
        Assert.Equal(HttpStatusCode.NotFound, otherDelete.StatusCode);
    }

    [Fact]
    public async Task The_last_completed_set_of_a_finished_workout_cannot_be_removed()
    {
        await using var session = await StartAsync();
        var id = await InsertAsync(session, DateTime.UtcNow.AddDays(-1), sets:
            [Done(100m, 5), Done(60m, 10, order: 1), new WorkoutSet { Order = 2, WeightKg = 20m, Reps = 8 }]);
        var (exerciseId, setIds) = await IdsAsync(session, id);
        var basePath = $"{ApiRoutes.Workouts}/{id}/exercises/{exerciseId}/sets";

        // A set that was never completed does not count, so it can go.
        using var draft = await session.App.SendAsync(HttpMethod.Delete, $"{basePath}/{setIds[2]}", session.Client);
        Assert.Equal(HttpStatusCode.OK, draft.StatusCode);

        // One of two completed sets can go and the totals follow.
        using var first = await session.App.SendAsync(HttpMethod.Delete, $"{basePath}/{setIds[0]}", session.Client);
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(600m, await HistoryVolumeAsync(session, id));

        // The last completed set stays.
        using var last = await session.App.SendAsync(HttpMethod.Delete, $"{basePath}/{setIds[1]}", session.Client);
        Assert.Equal(HttpStatusCode.BadRequest, last.StatusCode);
        Assert.Equal(WorkoutMessages.LastCompletedSet, (await last.ReadJsonAsync()).GetProperty("detail").GetString());
        await session.App.WithDbAsync(async context =>
            Assert.Equal(1, await context.WorkoutSets.CountAsync(set => set.WorkoutLogExercise.WorkoutLogId == id && set.CompletedAt != null)));
    }

    [Fact]
    public async Task A_discarded_workout_and_a_new_set_in_a_finished_workout_stay_closed()
    {
        await using var session = await StartAsync();
        var discarded = await InsertAsync(session, DateTime.UtcNow.AddDays(-2), WorkoutLogStatus.Discarded, sets: [Done(100m, 5)]);
        var finished = await InsertAsync(session, DateTime.UtcNow.AddDays(-1), sets: [Done(100m, 5)]);

        var (discardedExercise, discardedSets) = await ReadDbAsync(session, async context =>
        {
            var exercise = await context.WorkoutLogExercises.Include(item => item.Sets).FirstAsync(item => item.WorkoutLogId == discarded);
            return (exercise.Id, exercise.Sets.Select(set => set.Id).ToArray());
        });
        using var update = await session.App.SendAsync(
            HttpMethod.Put, $"{ApiRoutes.Workouts}/{discarded}/exercises/{discardedExercise}/sets/{discardedSets[0]}", session.Client, SetBody("Normal", 90m, 5));
        Assert.Equal(HttpStatusCode.Conflict, update.StatusCode);
        using var remove = await session.App.SendAsync(
            HttpMethod.Delete, $"{ApiRoutes.Workouts}/{discarded}/exercises/{discardedExercise}/sets/{discardedSets[0]}", session.Client);
        Assert.Equal(HttpStatusCode.Conflict, remove.StatusCode);

        // Adding a set to a finished workout is not offered: its completion time would have no place in the workout.
        var (exerciseId, _) = await IdsAsync(session, finished);
        using var add = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Workouts}/{finished}/exercises/{exerciseId}/sets", session.Client, SetBody("Normal", 50m, 5));
        Assert.Equal(HttpStatusCode.Conflict, add.StatusCode);
        Assert.Equal(WorkoutMessages.NotInProgress, (await add.ReadJsonAsync()).GetProperty("detail").GetString());
    }
}
