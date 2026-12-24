using System.Net;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Tests;

public sealed partial class WorkoutTests
{
    private static WorkoutSet Logged(decimal weight, int reps = 8, SetType type = SetType.Normal, bool isCompleted = true) =>
        new() { SetType = type, WeightKg = weight, Reps = reps, CompletedAt = isCompleted ? DateTime.UtcNow : null };

    // A workout of the past, written directly: the API cannot start one in the past.
    private static Task LogAsync(
        Session session,
        int daysAgo,
        int exerciseId,
        WorkoutSet[] sets,
        string username = "client1",
        WorkoutLogStatus status = WorkoutLogStatus.Completed) =>
        session.App.WithDbAsync(async context =>
        {
            var userId = (await context.Users.SingleAsync(user => user.Username == username)).Id;
            var startedAt = DateTime.UtcNow.AddDays(-daysAgo);
            for (var order = 0; order < sets.Length; order++)
            {
                sets[order].Order = order;
            }

            context.WorkoutLogs.Add(new WorkoutLog
            {
                UserId = userId,
                Name = "Raniji",
                Status = status,
                StartedAt = startedAt,
                EndedAt = status == WorkoutLogStatus.InProgress ? null : startedAt.AddHours(1),
                CreatedAt = startedAt,
                Exercises = [new WorkoutLogExercise { ExerciseId = exerciseId, Sets = sets.ToList() }],
            });
            await context.SaveChangesAsync();
        });

    private static async Task<JsonElement> PreviousOfNewWorkoutAsync(Session session, int exerciseId)
    {
        var id = await StartIdAsync(session);
        using var added = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/exercises", body: new { exerciseId });
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);
        return (await added.ReadJsonAsync()).GetProperty("exercises")[0].GetProperty("previous");
    }

    private static decimal[] Weights(JsonElement previous) =>
        previous.GetProperty("sets").EnumerateArray().Select(set => set.GetProperty("weightKg").GetDecimal()).ToArray();

    private static (decimal? Min, decimal? Max) Range(JsonElement previous)
    {
        static decimal? Read(JsonElement value) => value.ValueKind == JsonValueKind.Null ? null : value.GetDecimal();
        return (Read(previous.GetProperty("minUsualWeightKg")), Read(previous.GetProperty("maxUsualWeightKg")));
    }

    [Fact]
    public async Task Previous_sets_come_from_the_newest_finished_workout_of_each_exercise_with_a_working_set()
    {
        await using var session = await StartAsync();
        var bench = session.ExerciseIds[0];
        var squat = session.ExerciseIds[2];
        await LogAsync(session, 9, squat, [Logged(100m)]);
        await LogAsync(session, 8, bench, [Logged(50m)]);
        await LogAsync(session, 5, bench, [Logged(30m, type: SetType.WarmUp), Logged(60m), Logged(62.5m), Logged(65m, isCompleted: false)]);
        // None of these counts: only warm-ups, discarded, someone else's.
        await LogAsync(session, 4, bench, [Logged(20m, type: SetType.WarmUp)]);
        await LogAsync(session, 3, bench, [Logged(200m)], status: WorkoutLogStatus.Discarded);
        await LogAsync(session, 2, bench, [Logged(300m)], username: "client2");

        var id = await StartIdAsync(session);
        await AddExerciseWithSetAsync(session, id, bench);
        using var added = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/exercises", body: new { exerciseId = squat });
        var exercises = (await added.ReadJsonAsync()).GetProperty("exercises");

        var previous = exercises[0].GetProperty("previous");
        Assert.Equal([30m, 60m, 62.5m], Weights(previous));
        Assert.Equal("WarmUp", previous.GetProperty("sets")[0].GetProperty("setType").GetString());
        Assert.Equal([100m], Weights(exercises[1].GetProperty("previous")));
    }

    [Fact]
    public async Task The_usual_range_is_half_around_the_pooled_average_of_the_last_three_workouts()
    {
        await using var session = await StartAsync();
        var bench = session.ExerciseIds[0];
        await LogAsync(session, 10, bench, [Logged(500m)]);
        await LogAsync(session, 6, bench, [Logged(40m)]);
        await LogAsync(session, 4, bench, [Logged(60m), Logged(60m), Logged(0m), Logged(10m, type: SetType.WarmUp)]);
        await LogAsync(session, 2, bench, [Logged(80m)]);

        var previous = await PreviousOfNewWorkoutAsync(session, bench);

        // (40 + 60 + 60 + 80) / 4 = 60; the oldest workout, the warm-up and the 0 kg set are left out.
        Assert.Equal((30m, 90m), Range(previous));
        Assert.Equal([80m], Weights(previous));
    }

    [Theory]
    [InlineData(1, 100)]
    [InlineData(2, 0)]
    public async Task The_usual_range_needs_two_workouts_with_weights(int workouts, int weight)
    {
        await using var session = await StartAsync();
        for (var day = 1; day <= workouts; day++)
        {
            await LogAsync(session, day, session.ExerciseIds[0], [Logged(weight)]);
        }

        var previous = await PreviousOfNewWorkoutAsync(session, session.ExerciseIds[0]);

        Assert.Equal((null, null), Range(previous));
        Assert.Single(Weights(previous));
    }

    [Fact]
    public async Task Previous_of_a_unilateral_set_has_both_sides()
    {
        await using var session = await StartAsync();
        await LogAsync(session, 1, session.ExerciseIds[0],
            [new WorkoutSet { WeightKg = 20m, IsUnilateral = true, RepsLeft = 8, RepsRight = 7, CompletedAt = DateTime.UtcNow }]);

        var set = (await PreviousOfNewWorkoutAsync(session, session.ExerciseIds[0])).GetProperty("sets")[0];

        Assert.True(set.GetProperty("isUnilateral").GetBoolean());
        Assert.Equal((8, 7), (set.GetProperty("repsLeft").GetInt32(), set.GetProperty("repsRight").GetInt32()));
        Assert.Equal(JsonValueKind.Null, set.GetProperty("reps").ValueKind);
    }

    [Fact]
    public async Task Previous_follows_saves_and_swaps_and_is_left_out_of_a_finished_workout()
    {
        await using var session = await StartAsync();
        var bench = session.ExerciseIds[0];
        var row = session.ExerciseIds[3];
        await LogAsync(session, 3, bench, [Logged(60m)]);
        await LogAsync(session, 2, row, [Logged(45m)]);

        var id = await StartIdAsync(session);
        var ids = await AddExerciseWithSetAsync(session, id, bench);
        var exercisePath = $"{ApiRoutes.Workouts}/{id}/exercises/{ids.ExerciseId}";

        using var completed = await SendAsync(session, HttpMethod.Post, $"{exercisePath}/sets/{ids.SetId}/complete");
        Assert.Equal([60m], Weights((await completed.ReadJsonAsync()).GetProperty("exercises")[0].GetProperty("previous")));
        using var updated = await SendAsync(session, HttpMethod.Put, $"{exercisePath}/sets/{ids.SetId}", body: SetBody(70m));
        Assert.Equal([60m], Weights((await updated.ReadJsonAsync()).GetProperty("exercises")[0].GetProperty("previous")));
        using var active = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Workouts}/active");
        Assert.Equal([60m], Weights((await active.ReadJsonAsync()).GetProperty("exercises")[0].GetProperty("previous")));

        using var swapped = await SendAsync(session, HttpMethod.Put, $"{exercisePath}/swap", body: new { exerciseId = row });
        Assert.Equal([45m], Weights((await swapped.ReadJsonAsync()).GetProperty("exercises")[0].GetProperty("previous")));
        using var added = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/exercises", body: new { exerciseId = session.ExerciseIds[1] });
        // Never done before.
        Assert.Equal(JsonValueKind.Null, (await added.ReadJsonAsync()).GetProperty("exercises")[1].GetProperty("previous").ValueKind);

        await AddCompletedSetAsync(session, id);
        using var finished = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{id}/finish", body: new { });
        Assert.Equal(HttpStatusCode.OK, finished.StatusCode);
        Assert.All((await finished.ReadJsonAsync()).GetProperty("exercises").EnumerateArray(),
            item => Assert.Equal(JsonValueKind.Null, item.GetProperty("previous").ValueKind));
    }
}
