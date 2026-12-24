using System.Net;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Tests;

public sealed partial class WorkoutTests
{
    private const string Weight = nameof(RecordType.Weight);
    private const string Reps = nameof(RecordType.Reps);
    private const string Volume = nameof(RecordType.Volume);

    private static async Task<int> AddExerciseIdAsync(Session session, int workoutId, int exerciseId)
    {
        using var added = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{workoutId}/exercises", body: new { exerciseId });
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        return (await added.ReadJsonAsync()).GetProperty("exercises").EnumerateArray()
            .Single(item => item.GetProperty("exerciseId").GetInt32() == exerciseId).GetProperty("id").GetInt32();
    }

    // Adds a set and completes it; answers with the set as the completing call returned it.
    private static async Task<JsonElement> DoSetAsync(Session session, int workoutId, int logExerciseId, object body)
    {
        var sets = $"{ApiRoutes.Workouts}/{workoutId}/exercises/{logExerciseId}/sets";
        using var added = await SendAsync(session, HttpMethod.Post, sets, body: body);
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        var setId = SetsOf(await added.ReadJsonAsync(), logExerciseId).Last().GetProperty("id").GetInt32();
        using var done = await SendAsync(session, HttpMethod.Post, $"{sets}/{setId}/complete");
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
        return SetsOf(await done.ReadJsonAsync(), logExerciseId).Single(set => set.GetProperty("id").GetInt32() == setId);
    }

    private static List<JsonElement> SetsOf(JsonElement workout, int logExerciseId) =>
        workout.GetProperty("exercises").EnumerateArray()
            .Single(item => item.GetProperty("id").GetInt32() == logExerciseId)
            .GetProperty("sets").EnumerateArray().ToList();

    private static string[] RecordsOf(JsonElement set) =>
        set.GetProperty("records").EnumerateArray().Select(item => item.GetString()!).ToArray();

    private static string[][] AllRecords(JsonElement workout) =>
        workout.GetProperty("exercises")[0].GetProperty("sets").EnumerateArray().Select(RecordsOf).ToArray();

    private static async Task<List<Notification>> RecordNotificationsAsync(Session session)
    {
        var found = new List<Notification>();
        await session.App.WithDbAsync(async context => found = await context.Notifications
            .Where(item => item.Type == NotificationType.PersonalRecord)
            .ToListAsync());
        return found;
    }

    private static async Task<JsonElement> ReadWorkoutAsync(Session session, int workoutId)
    {
        using var response = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Workouts}/{workoutId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    [Theory]
    [InlineData(65, 5, new[] { "Weight" })]
    [InlineData(40, 11, new[] { "Reps" })]
    [InlineData(60, 9, new[] { "Volume" })]
    [InlineData(70, 12, new[] { "Weight", "Reps", "Volume" })]
    [InlineData(60, 8, new string[0])]
    public async Task A_completed_set_is_flagged_only_for_what_it_beats_strictly(int weight, int reps, string[] expected)
    {
        await using var session = await StartAsync();
        // Best weight 60, most reps 10 and best volume 500, each from another set.
        await LogAsync(session, 3, session.ExerciseIds[0], [Logged(60m, 8), Logged(50m, 10), Logged(30m, 10)]);
        var id = await StartIdAsync(session);
        var exercise = await AddExerciseIdAsync(session, id, session.ExerciseIds[0]);

        var set = await DoSetAsync(session, id, exercise, SetBody(weight, reps));

        Assert.Equal(expected, RecordsOf(set));
    }

    [Fact]
    public async Task An_exercise_done_for_the_first_time_has_no_record_and_no_notification()
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session);
        var exercise = await AddExerciseIdAsync(session, id, session.ExerciseIds[0]);
        await DoSetAsync(session, id, exercise, SetBody(60m));
        var heavier = await DoSetAsync(session, id, exercise, SetBody(100m));

        using var finished = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/finish", body: new { });

        Assert.Equal(HttpStatusCode.OK, finished.StatusCode);
        Assert.Empty(RecordsOf(heavier));
        Assert.All(AllRecords(await finished.ReadJsonAsync()), Assert.Empty);
        Assert.Empty(await RecordNotificationsAsync(session));
    }

    [Fact]
    public async Task Warm_ups_unticked_sets_discarded_workouts_and_other_users_are_not_in_the_baseline()
    {
        await using var session = await StartAsync();
        var bench = session.ExerciseIds[0];
        await LogAsync(session, 6, bench, [Logged(50m), Logged(200m, type: SetType.WarmUp), Logged(300m, isCompleted: false)]);
        await LogAsync(session, 5, bench, [Logged(400m)], status: WorkoutLogStatus.Discarded);
        await LogAsync(session, 4, bench, [Logged(500m)], username: "client2");
        var id = await StartIdAsync(session);
        var exercise = await AddExerciseIdAsync(session, id, bench);

        var warmUp = await DoSetAsync(session, id, exercise, new { setType = nameof(SetType.WarmUp), weightKg = 90m, reps = 8 });
        var working = await DoSetAsync(session, id, exercise, SetBody(55m));

        Assert.Empty(RecordsOf(warmUp));
        Assert.Equal([Weight, Volume], RecordsOf(working));
    }

    [Fact]
    public async Task A_later_set_must_also_beat_the_earlier_ones_and_an_untick_gives_the_record_back()
    {
        await using var session = await StartAsync();
        await LogAsync(session, 3, session.ExerciseIds[0], [Logged(50m)]);
        var id = await StartIdAsync(session);
        var exercise = await AddExerciseIdAsync(session, id, session.ExerciseIds[0]);
        await DoSetAsync(session, id, exercise, SetBody(60m));
        var better = await DoSetAsync(session, id, exercise, SetBody(70m));
        var weaker = await DoSetAsync(session, id, exercise, SetBody(65m));

        Assert.Equal([Weight, Volume], RecordsOf(better));
        Assert.Empty(RecordsOf(weaker));

        var setId = better.GetProperty("id").GetInt32();
        using var unticked = await SendAsync(session, HttpMethod.Delete, $"{ApiRoutes.Workouts}/{id}/exercises/{exercise}/sets/{setId}/complete");

        // Without the 70 kg set, the 65 kg one beats the 60 kg one before it.
        Assert.Equal([[Weight, Volume], [], [Weight, Volume]], AllRecords(await unticked.ReadJsonAsync()));
    }

    // Only a plan workout can hold an exercise twice, so the second entry is written directly.
    [Fact]
    public async Task An_exercise_that_is_twice_in_the_workout_counts_as_one()
    {
        await using var session = await StartAsync();
        var bench = session.ExerciseIds[0];
        await LogAsync(session, 3, bench, [Logged(50m)]);
        var id = await StartIdAsync(session);
        var first = await AddExerciseIdAsync(session, id, bench);
        var second = 0;
        await session.App.WithDbAsync(async context =>
        {
            var entry = new WorkoutLogExercise { WorkoutLogId = id, ExerciseId = bench, Order = 1 };
            context.WorkoutLogExercises.Add(entry);
            await context.SaveChangesAsync();
            second = entry.Id;
        });
        await DoSetAsync(session, id, first, SetBody(70m));

        var weaker = await DoSetAsync(session, id, second, SetBody(60m));
        var better = await DoSetAsync(session, id, second, SetBody(80m));
        using var finished = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/finish", body: new { });

        Assert.Empty(RecordsOf(weaker));
        Assert.Equal([Weight, Volume], RecordsOf(better));
        Assert.Equal(HttpStatusCode.OK, finished.StatusCode);
        var notification = Assert.Single(await RecordNotificationsAsync(session));
        Assert.Equal("Oboreni rekordi: Potisak (težina, volumen).", notification.Body);
    }

    [Fact]
    public async Task A_unilateral_set_counts_its_higher_side_and_a_bodyweight_set_only_its_reps()
    {
        await using var session = await StartAsync();
        await LogAsync(session, 3, session.ExerciseIds[0], [Logged(20m, 8)]);
        await LogAsync(session, 3, session.ExerciseIds[1], [Logged(0m, 8)]);
        var id = await StartIdAsync(session);
        var row = await AddExerciseIdAsync(session, id, session.ExerciseIds[0]);
        var pullUp = await AddExerciseIdAsync(session, id, session.ExerciseIds[1]);

        var unilateral = await DoSetAsync(session, id, row,
            new { setType = nameof(SetType.Normal), weightKg = 20m, isUnilateral = true, repsLeft = 9, repsRight = 7 });
        var bodyweight = await DoSetAsync(session, id, pullUp, SetBody(0m, 10));

        Assert.Equal([Reps, Volume], RecordsOf(unilateral));
        Assert.Equal([Reps], RecordsOf(bodyweight));
    }

    [Fact]
    public async Task A_finished_workout_is_measured_only_against_workouts_that_started_before_it()
    {
        await using var session = await StartAsync();
        var bench = session.ExerciseIds[0];
        await LogAsync(session, 10, bench, [Logged(60m)]);
        await LogAsync(session, 5, bench, [Logged(70m)]);
        await LogAsync(session, 3, bench, [Logged(80m)]);
        var ids = new List<int>();
        await session.App.WithDbAsync(async context =>
            ids = await context.WorkoutLogs.OrderBy(log => log.StartedAt).Select(log => log.Id).ToListAsync());

        Assert.Equal([[]], AllRecords(await ReadWorkoutAsync(session, ids[0])));
        Assert.Equal([[Weight, Volume]], AllRecords(await ReadWorkoutAsync(session, ids[1])));
        Assert.Equal([[Weight, Volume]], AllRecords(await ReadWorkoutAsync(session, ids[2])));
        using var foreign = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Workouts}/{ids[1]}", session.Client2);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
    }

    [Theory]
    [InlineData(nameof(WorkoutEndMode.Now))]
    [InlineData(nameof(WorkoutEndMode.Custom))]
    [InlineData(nameof(WorkoutEndMode.LastSet))]
    public async Task Finishing_with_records_stores_one_notification_and_later_edits_add_none(string endMode)
    {
        await using var session = await StartAsync();
        await LogAsync(session, 3, session.ExerciseIds[0], [Logged(50m)]);
        await LogAsync(session, 3, session.ExerciseIds[2], [Logged(100m, 8)]);
        var id = await StartIdAsync(session);
        var bench = await AddExerciseIdAsync(session, id, session.ExerciseIds[0]);
        var squat = await AddExerciseIdAsync(session, id, session.ExerciseIds[2]);
        await DoSetAsync(session, id, bench, SetBody(60m));
        await DoSetAsync(session, id, bench, SetBody(70m));
        await DoSetAsync(session, id, squat, SetBody(100m, 9));
        object body = endMode == nameof(WorkoutEndMode.Custom) ? new { endMode, endedAt = DateTime.UtcNow } : new { endMode };

        using var finished = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/finish", body: body);
        using var again = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/finish", body: body);
        using var edited = await SendAsync(session, HttpMethod.Put, $"{ApiRoutes.Workouts}/{id}/end-time", body: new { endedAt = DateTime.UtcNow });

        Assert.Equal(HttpStatusCode.OK, finished.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var notification = Assert.Single(await RecordNotificationsAsync(session));
        Assert.Equal(NotificationMessages.PersonalRecordTitle, notification.Title);
        Assert.Equal("Oboreni rekordi: Potisak (težina, volumen), Čučanj (ponavljanja, volumen).", notification.Body);
        Assert.Equal(id, notification.TargetId);
        Assert.Equal(await session.App.UserIdAsync("client1"), notification.UserId);
    }

    [Fact]
    public async Task Editing_a_set_of_a_finished_workout_recomputes_its_records()
    {
        await using var session = await StartAsync();
        await LogAsync(session, 3, session.ExerciseIds[0], [Logged(50m)]);
        var id = await StartIdAsync(session);
        var exercise = await AddExerciseIdAsync(session, id, session.ExerciseIds[0]);
        var set = await DoSetAsync(session, id, exercise, SetBody(60m));
        using var finished = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/finish", body: new { });

        using var edited = await SendAsync(session, HttpMethod.Put,
            $"{ApiRoutes.Workouts}/{id}/exercises/{exercise}/sets/{set.GetProperty("id").GetInt32()}", body: SetBody(40m));

        Assert.Equal([[Weight, Volume]], AllRecords(await finished.ReadJsonAsync()));
        Assert.Equal([[]], AllRecords(await edited.ReadJsonAsync()));
    }

    [Fact]
    public void The_notification_names_at_most_five_exercises()
    {
        var exercises = Enumerable.Range(1, 7)
            .Select(number => ($"V{number}", (IReadOnlyList<RecordType>)[RecordType.Weight]))
            .ToList();

        var body = NotificationMessages.PersonalRecordBody(exercises);

        Assert.Equal("Oboreni rekordi: V1 (težina), V2 (težina), V3 (težina), V4 (težina), V5 (težina) i još 2.", body);
    }
}
