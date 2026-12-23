using System.Net;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Tests;

// Replacing an exercise of a plan row (7.1a): the row stays, and logged workouts keep what was performed. Only
// finished workouts are sure to keep their link to the row; one in progress from an own plan can lose it.
public sealed partial class WorkoutTests
{
    private enum PlanOwner
    {
        ClientsOwn,
        Trainer,
        ClientCopy,
    }

    [Theory]
    [InlineData(nameof(PlanOwner.ClientsOwn))]
    [InlineData(nameof(PlanOwner.Trainer))]
    [InlineData(nameof(PlanOwner.ClientCopy))]
    public async Task A_replaced_exercise_keeps_the_row_and_its_targets(string owner)
    {
        await using var session = await StartAsync();
        var (path, token) = await PlanRouteAsync(session, Enum.Parse<PlanOwner>(owner));
        var before = await ReadPlanAsync(session, path, token);

        var after = await ReplaceAsync(session, path, token, before, row: 0, session.ExerciseIds[2]);

        var was = before.GetProperty("workouts")[0].GetProperty("exercises");
        var now = after.GetProperty("workouts")[0].GetProperty("exercises");
        Assert.Equal(session.ExerciseIds[2], now[0].GetProperty("exerciseId").GetInt32());
        Assert.Equal(session.ExerciseIds[1], now[1].GetProperty("exerciseId").GetInt32());
        Assert.Equal(was[0].GetProperty("id").GetInt32(), now[0].GetProperty("id").GetInt32());
        Assert.Equal(Targets(was[0]), Targets(now[0]));
    }

    [Theory]
    [InlineData(nameof(PlanOwner.ClientsOwn))]
    [InlineData(nameof(PlanOwner.Trainer))]
    [InlineData(nameof(PlanOwner.ClientCopy))]
    public async Task A_replacement_with_another_users_custom_exercise_is_refused(string owner)
    {
        await using var session = await StartAsync();
        var (path, token) = await PlanRouteAsync(session, Enum.Parse<PlanOwner>(owner));
        var before = await ReadPlanAsync(session, path, token);
        var foreignId = 0;
        await session.App.WithDbAsync(async context =>
        {
            var foreign = new Exercise
            {
                Name = "Tuđa vježba",
                MuscleGroupId = session.MuscleGroupId,
                EquipmentTypeId = session.EquipmentTypeId,
                IsCustom = true,
                CreatedById = (await context.Users.SingleAsync(user => user.Username == "client2")).Id,
            };
            context.Exercises.Add(foreign);
            await context.SaveChangesAsync();
            foreignId = foreign.Id;
        });

        using var response = await SendAsync(session, HttpMethod.Put, path, token, await ReplacedBodyAsync(session, before, 0, foreignId));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(PlanMessages.ExerciseMissing, await response.Content.ReadAsStringAsync());
        Assert.Equal(before.GetRawText(), (await ReadPlanAsync(session, path, token)).GetRawText());
    }

    [Theory]
    [InlineData(nameof(PlanOwner.ClientsOwn))]
    [InlineData(nameof(PlanOwner.ClientCopy))]
    public async Task A_finished_workout_keeps_its_exercise_and_link_when_the_plan_row_is_replaced(string owner)
    {
        await using var session = await StartAsync();
        var kind = Enum.Parse<PlanOwner>(owner);
        var (path, token) = await PlanRouteAsync(session, kind);
        var workout = await StartFromAsync(session, kind);
        await CompleteFirstExerciseSetAsync(session, workout);
        var workoutId = workout.GetProperty("id").GetInt32();
        using var finished = await FinishAsync(session, workoutId, updateRoutine: false);
        Assert.Equal(HttpStatusCode.OK, finished.StatusCode);
        var rows = await LogRowsAsync(session, workoutId);

        await ReplaceAsync(session, path, token, await ReadPlanAsync(session, path, token), row: 0, session.ExerciseIds[2]);

        Assert.All(rows, row => Assert.NotNull(row.PlanExerciseId));
        Assert.Equal(rows, await LogRowsAsync(session, workoutId));
    }

    [Fact]
    public async Task A_replacement_during_an_own_plan_workout_unlinks_only_that_row_and_offers_no_routine_update()
    {
        await using var session = await StartAsync();
        var (path, token) = await PlanRouteAsync(session, PlanOwner.ClientsOwn);
        var workout = await StartFromAsync(session, PlanOwner.ClientsOwn);
        var workoutId = workout.GetProperty("id").GetInt32();
        var rows = await LogRowsAsync(session, workoutId);

        await ReplaceAsync(session, path, token, await ReadPlanAsync(session, path, token), row: 0, session.ExerciseIds[2]);

        Assert.Equal(new[] { rows[0] with { PlanExerciseId = null }, rows[1] }, await LogRowsAsync(session, workoutId));
        using var active = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Workouts}/active");
        Assert.Equal(0, (await active.ReadJsonAsync()).GetProperty("routineUpdateOptions").GetArrayLength());
    }

    [Fact]
    public async Task A_row_the_client_already_swapped_is_not_changed_by_a_replacement_in_the_plan()
    {
        await using var session = await StartAsync();
        var (path, token) = await PlanRouteAsync(session, PlanOwner.ClientsOwn);
        var workout = await SwapAsync(session, await StartFromAsync(session, PlanOwner.ClientsOwn), 0, session.ExerciseIds[3]);
        var workoutId = workout.GetProperty("id").GetInt32();
        var rows = await LogRowsAsync(session, workoutId);

        await ReplaceAsync(session, path, token, await ReadPlanAsync(session, path, token), row: 0, session.ExerciseIds[2]);

        Assert.All(rows, row => Assert.NotNull(row.PlanExerciseId));
        Assert.Equal(rows, await LogRowsAsync(session, workoutId));
        // The client's own swap is still offered, now against the new exercise of the plan.
        using var active = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Workouts}/active");
        var option = Assert.Single((await active.ReadJsonAsync()).GetProperty("routineUpdateOptions").EnumerateArray());
        Assert.Equal("Čučanj", option.GetProperty("planExerciseName").GetString());
        Assert.Equal("Veslanje", option.GetProperty("workoutExerciseName").GetString());
    }

    // Every set of a plan exercise with its id and targets; a save renumbers the order, so it is left out.
    private static List<string> Targets(JsonElement exercise) => exercise.GetProperty("sets").EnumerateArray()
        .Select(set => string.Join(
            '|',
            new[] { "id", "setType", "targetReps", "targetRepsMax", "targetRir", "isUnilateral" }
                .Select(name => set.GetProperty(name).GetRawText())))
        .ToList();

    private sealed record LogRow(int ExerciseId, int? PlanExerciseId);

    private static async Task<List<LogRow>> LogRowsAsync(Session session, int workoutId)
    {
        var rows = new List<LogRow>();
        await session.App.WithDbAsync(async context => rows = await context.WorkoutLogExercises
            .Where(item => item.WorkoutLogId == workoutId)
            .OrderBy(item => item.Order)
            .Select(item => new LogRow(item.ExerciseId, item.PlanExerciseId))
            .ToListAsync());
        return rows;
    }

    private static async Task<JsonElement> StartFromAsync(Session session, PlanOwner owner)
    {
        var planWorkoutId = owner == PlanOwner.ClientsOwn ? session.OwnWorkoutId : session.BoughtWorkoutId;
        using var started = await SendAsync(session, HttpMethod.Post, ApiRoutes.Workouts, body: new { planWorkoutId });
        Assert.Equal(HttpStatusCode.Created, started.StatusCode);
        return await started.ReadJsonAsync();
    }

    // Where each of the three editors reads and saves, and who uses it.
    private static async Task<(string Path, string Token)> PlanRouteAsync(Session session, PlanOwner owner)
    {
        var catalogPlanId = 0;
        await session.App.WithDbAsync(async context =>
        {
            (await context.TrainerVerifications.SingleAsync()).Status = TrainerVerificationStatus.Verified;
            await context.SaveChangesAsync();
            var catalog = await context.PlanWorkouts.Where(item => item.Id == session.CatalogWorkoutId).Select(item => item.Plan).SingleAsync();
            catalog.IsTemplate = true;
            await context.SaveChangesAsync();
            catalogPlanId = catalog.Id;
        });

        return owner switch
        {
            PlanOwner.ClientsOwn => ($"{ApiRoutes.PersonalPlans}/{session.OwnPlanId}", session.Client),
            PlanOwner.Trainer => ($"{ApiRoutes.Plans}/{catalogPlanId}", session.Trainer),
            _ => ($"{ApiRoutes.ClientPlans}/{session.BoughtClientPlanId}/content", session.Trainer),
        };
    }

    private static async Task<JsonElement> ReadPlanAsync(Session session, string path, string token)
    {
        using var response = await SendAsync(session, HttpMethod.Get, path, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private static async Task<JsonElement> ReplaceAsync(
        Session session, string path, string token, JsonElement plan, int row, int exerciseId)
    {
        var body = await ReplacedBodyAsync(session, plan, row, exerciseId);
        using var response = await SendAsync(session, HttpMethod.Put, path, token, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    // The plan as it was read, with every id and another exercise on one row. The fields a route does not have are
    // ignored by it, so one body serves all three.
    private static async Task<object> ReplacedBodyAsync(Session session, JsonElement plan, int row, int exerciseId)
    {
        var splitTypeId = 0;
        await session.App.WithDbAsync(async context => splitTypeId = (await context.SplitTypes.SingleAsync()).Id);
        return new
        {
            name = "Moj plan",
            splitTypeId,
            durationWeeks = 4,
            price = 10m,
            workouts = plan.GetProperty("workouts").EnumerateArray().Select(workout => new
            {
                id = workout.GetProperty("id").GetInt32(),
                name = workout.GetProperty("name").GetString(),
                exercises = workout.GetProperty("exercises").EnumerateArray().Select((exercise, index) => new
                {
                    id = exercise.GetProperty("id").GetInt32(),
                    exerciseId = index == row ? exerciseId : exercise.GetProperty("exerciseId").GetInt32(),
                    sets = exercise.GetProperty("sets"),
                }).ToList(),
            }).ToList(),
        };
    }
}
