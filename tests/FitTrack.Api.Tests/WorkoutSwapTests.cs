using System.Net;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Tests;

public sealed partial class WorkoutTests
{
    private static string Swap(int workoutId, int exerciseId) => $"{ApiRoutes.Workouts}/{workoutId}/exercises/{exerciseId}/swap";

    private static async Task<JsonElement> StartOwnAsync(Session session)
    {
        using var started = await SendAsync(session, HttpMethod.Post, ApiRoutes.Workouts, body: new { planWorkoutId = session.OwnWorkoutId });
        Assert.Equal(HttpStatusCode.Created, started.StatusCode);
        return await started.ReadJsonAsync();
    }

    private static async Task<JsonElement> SwapAsync(Session session, JsonElement workout, int index, int newExerciseId)
    {
        using var swapped = await SendAsync(
            session,
            HttpMethod.Put,
            $"{ApiRoutes.Workouts}/{workout.GetProperty("id").GetInt32()}/exercises/{workout.GetProperty("exercises")[index].GetProperty("id").GetInt32()}/swap",
            body: new { exerciseId = newExerciseId });
        Assert.Equal(HttpStatusCode.OK, swapped.StatusCode);
        return await swapped.ReadJsonAsync();
    }

    private static async Task<HttpResponseMessage> FinishAsync(Session session, int workoutId, bool updateRoutine, string? token = null) =>
        await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{workoutId}/finish", token, new { updateRoutine });

    // Logs one completed set on the first exercise of the workout so that it can be finished.
    private static async Task CompleteFirstExerciseSetAsync(Session session, JsonElement workout)
    {
        var workoutId = workout.GetProperty("id").GetInt32();
        var exerciseId = workout.GetProperty("exercises")[0].GetProperty("id").GetInt32();
        using var added = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{workoutId}/exercises/{exerciseId}/sets", body: SetBody());
        var setId = (await added.ReadJsonAsync()).GetProperty("exercises")[0].GetProperty("sets")[0].GetProperty("id").GetInt32();
        using var done = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{workoutId}/exercises/{exerciseId}/sets/{setId}/complete");
        Assert.Equal(HttpStatusCode.OK, done.StatusCode);
    }

    private static async Task<List<int>> PlanExerciseIdsAsync(Session session, int planWorkoutId)
    {
        var ids = new List<int>();
        await session.App.WithDbAsync(async context => ids = await context.PlanExercises
            .Where(item => item.PlanWorkoutId == planWorkoutId)
            .OrderBy(item => item.Order)
            .Select(item => item.ExerciseId)
            .ToListAsync());
        return ids;
    }

    [Fact]
    public async Task A_swap_keeps_the_position_discards_the_sets_and_starts_the_new_exercise_empty()
    {
        await using var session = await StartAsync();
        var workout = await StartOwnAsync(session);
        var workoutId = workout.GetProperty("id").GetInt32();
        var firstId = workout.GetProperty("exercises")[0].GetProperty("id").GetInt32();
        using var added = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{workoutId}/exercises/{firstId}/sets", body: SetBody());
        Assert.Equal(HttpStatusCode.OK, added.StatusCode);

        var after = await SwapAsync(session, workout, 0, session.ExerciseIds[2]);

        var exercises = after.GetProperty("exercises");
        Assert.Equal(2, exercises.GetArrayLength());
        Assert.Equal(session.ExerciseIds[2], exercises[0].GetProperty("exerciseId").GetInt32());
        Assert.Equal(firstId, exercises[0].GetProperty("id").GetInt32());
        Assert.Equal(0, exercises[0].GetProperty("order").GetInt32());
        Assert.Equal(0, exercises[0].GetProperty("sets").GetArrayLength());
        Assert.Equal(0, exercises[0].GetProperty("targets").GetArrayLength());
        Assert.Equal(session.ExerciseIds[1], exercises[1].GetProperty("exerciseId").GetInt32());
        await session.App.WithDbAsync(async context => Assert.Equal(0, await context.WorkoutSets.CountAsync()));
    }

    [Fact]
    public async Task A_swap_for_an_exercise_already_in_the_workout_or_the_same_one_is_refused()
    {
        await using var session = await StartAsync();
        var workout = await StartOwnAsync(session);
        var firstId = workout.GetProperty("exercises")[0].GetProperty("id").GetInt32();
        var path = $"{ApiRoutes.Workouts}/{workout.GetProperty("id").GetInt32()}/exercises/{firstId}/swap";

        using var duplicate = await SendAsync(session, HttpMethod.Put, path, body: new { exerciseId = session.ExerciseIds[1] });
        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
        Assert.Equal(WorkoutMessages.ExerciseAlreadyAdded, await DetailAsync(duplicate));

        using var same = await SendAsync(session, HttpMethod.Put, path, body: new { exerciseId = session.ExerciseIds[0] });
        Assert.Equal(HttpStatusCode.Conflict, same.StatusCode);

        using var empty = await SendAsync(session, HttpMethod.Put, path, body: new { exerciseId = 0 });
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }

    [Fact]
    public async Task A_swap_for_a_deleted_or_foreign_custom_exercise_is_refused_and_changes_nothing()
    {
        await using var session = await StartAsync();
        var workout = await StartOwnAsync(session);
        var firstId = workout.GetProperty("exercises")[0].GetProperty("id").GetInt32();
        var path = $"{ApiRoutes.Workouts}/{workout.GetProperty("id").GetInt32()}/exercises/{firstId}/swap";

        var foreignId = 0;
        var deletedId = 0;
        await session.App.WithDbAsync(async context =>
        {
            var clientId = (await context.Users.SingleAsync(user => user.Username == "client2")).Id;
            var foreign = new Exercise { Name = "Tuđa vježba", MuscleGroupId = session.MuscleGroupId, EquipmentTypeId = session.EquipmentTypeId, IsCustom = true, CreatedById = clientId };
            var deleted = new Exercise { Name = "Obrisana", MuscleGroupId = session.MuscleGroupId, EquipmentTypeId = session.EquipmentTypeId, IsDeleted = true };
            context.Exercises.AddRange(foreign, deleted);
            await context.SaveChangesAsync();
            foreignId = foreign.Id;
            deletedId = deleted.Id;
        });

        foreach (var exerciseId in new[] { foreignId, deletedId, 999999 })
        {
            using var response = await SendAsync(session, HttpMethod.Put, path, body: new { exerciseId });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(WorkoutMessages.ExerciseUnavailable, await DetailAsync(response));
        }

        await session.App.WithDbAsync(async context =>
            Assert.Equal(session.ExerciseIds[0], (await context.WorkoutLogExercises.SingleAsync(item => item.Id == firstId)).ExerciseId));
    }

    [Fact]
    public async Task A_swap_needs_a_workout_in_progress_that_belongs_to_the_caller()
    {
        await using var session = await StartAsync();
        var workout = await StartOwnAsync(session);
        var workoutId = workout.GetProperty("id").GetInt32();
        var firstId = workout.GetProperty("exercises")[0].GetProperty("id").GetInt32();

        using var foreign = await SendAsync(session, HttpMethod.Put, Swap(workoutId, firstId), session.Client2, new { exerciseId = session.ExerciseIds[2] });
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        using var wrongExercise = await SendAsync(session, HttpMethod.Put, Swap(workoutId, 999999), body: new { exerciseId = session.ExerciseIds[2] });
        Assert.Equal(HttpStatusCode.NotFound, wrongExercise.StatusCode);

        using var trainer = await SendAsync(session, HttpMethod.Put, Swap(workoutId, firstId), session.Trainer, new { exerciseId = session.ExerciseIds[2] });
        Assert.Equal(HttpStatusCode.Forbidden, trainer.StatusCode);

        using var discarded = await SendAsync(session, HttpMethod.Post, $"{ApiRoutes.Workouts}/{workoutId}/discard");
        Assert.Equal(HttpStatusCode.OK, discarded.StatusCode);
        using var late = await SendAsync(session, HttpMethod.Put, Swap(workoutId, firstId), body: new { exerciseId = session.ExerciseIds[2] });
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);
        Assert.Equal(WorkoutMessages.NotInProgress, await DetailAsync(late));
    }

    [Fact]
    public async Task Routine_options_list_net_swaps_only_and_only_for_an_own_plan()
    {
        await using var session = await StartAsync();
        var workout = await StartOwnAsync(session);
        Assert.Equal(0, workout.GetProperty("routineUpdateOptions").GetArrayLength());

        var swapped = await SwapAsync(session, workout, 0, session.ExerciseIds[2]);
        var options = swapped.GetProperty("routineUpdateOptions");
        Assert.Equal(1, options.GetArrayLength());
        Assert.Equal("Potisak", options[0].GetProperty("planExerciseName").GetString());
        Assert.Equal("Čučanj", options[0].GetProperty("workoutExerciseName").GetString());

        // A to B and back to A is no change.
        var back = await SwapAsync(session, swapped, 0, session.ExerciseIds[0]);
        Assert.Equal(0, back.GetProperty("routineUpdateOptions").GetArrayLength());

        // A removed exercise and a newly added one never count, even with a different exercise at the same place.
        var again = await SwapAsync(session, back, 0, session.ExerciseIds[2]);
        using var removed = await SendAsync(
            session,
            HttpMethod.Delete,
            $"{ApiRoutes.Workouts}/{again.GetProperty("id").GetInt32()}/exercises/{again.GetProperty("exercises")[0].GetProperty("id").GetInt32()}");
        var afterRemove = await removed.ReadJsonAsync();
        Assert.Equal(0, afterRemove.GetProperty("routineUpdateOptions").GetArrayLength());

        // The plan changed in the meantime: the plan exercise now has the exercise of the workout, so nothing is left.
        var second = await SwapAsync(session, afterRemove, 0, session.ExerciseIds[3]);
        Assert.Equal(1, second.GetProperty("routineUpdateOptions").GetArrayLength());
        await session.App.WithDbAsync(async context =>
        {
            var planExercise = await context.PlanExercises.SingleAsync(item => item.PlanWorkoutId == session.OwnWorkoutId && item.Order == 1);
            planExercise.ExerciseId = session.ExerciseIds[3];
            await context.SaveChangesAsync();
        });
        using var read = await SendAsync(session, HttpMethod.Get, $"{ApiRoutes.Workouts}/active");
        Assert.Equal(0, (await read.ReadJsonAsync()).GetProperty("routineUpdateOptions").GetArrayLength());
    }

    [Fact]
    public async Task A_bought_plan_workout_never_lists_options_and_refuses_the_routine_update()
    {
        await using var session = await StartAsync();
        using var started = await SendAsync(session, HttpMethod.Post, ApiRoutes.Workouts, body: new { planWorkoutId = session.BoughtWorkoutId });
        var workout = await started.ReadJsonAsync();
        var swapped = await SwapAsync(session, workout, 0, session.ExerciseIds[2]);
        Assert.Equal(0, swapped.GetProperty("routineUpdateOptions").GetArrayLength());
        await CompleteFirstExerciseSetAsync(session, swapped);

        using var refused = await FinishAsync(session, swapped.GetProperty("id").GetInt32(), updateRoutine: true);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(WorkoutMessages.RoutineUpdateNotAllowed, await DetailAsync(refused));
        await session.App.WithDbAsync(async context =>
            Assert.Equal(FitTrack.Api.Entities.Enums.WorkoutLogStatus.InProgress, (await context.WorkoutLogs.SingleAsync()).Status));

        using var finished = await FinishAsync(session, swapped.GetProperty("id").GetInt32(), updateRoutine: false);
        Assert.Equal(HttpStatusCode.OK, finished.StatusCode);
        Assert.Equal(new[] { session.ExerciseIds[0], session.ExerciseIds[1] }, await PlanExerciseIdsAsync(session, session.BoughtWorkoutId));
    }

    [Fact]
    public async Task An_empty_workout_refuses_the_routine_update()
    {
        await using var session = await StartAsync();
        var id = await StartIdAsync(session);
        await AddCompletedSetAsync(session, id);

        using var refused = await FinishAsync(session, id, updateRoutine: true);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(WorkoutMessages.RoutineUpdateNotAllowed, await DetailAsync(refused));
    }

    [Fact]
    public async Task Finishing_an_own_plan_workout_updates_the_plan_only_when_asked()
    {
        await using var session = await StartAsync();
        var workout = await StartOwnAsync(session);
        var swapped = await SwapAsync(session, workout, 0, session.ExerciseIds[2]);
        await CompleteFirstExerciseSetAsync(session, swapped);
        var workoutId = swapped.GetProperty("id").GetInt32();

        using var declined = await FinishAsync(session, workoutId, updateRoutine: false);
        Assert.Equal(HttpStatusCode.OK, declined.StatusCode);
        Assert.Equal(new[] { session.ExerciseIds[0], session.ExerciseIds[1] }, await PlanExerciseIdsAsync(session, session.OwnWorkoutId));

        // Second round: accepted. The sets of the plan stay as they were.
        var next = await StartOwnAsync(session);
        var nextSwapped = await SwapAsync(session, next, 1, session.ExerciseIds[3]);
        await CompleteFirstExerciseSetAsync(session, nextSwapped);
        using var accepted = await FinishAsync(session, nextSwapped.GetProperty("id").GetInt32(), updateRoutine: true);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        Assert.Equal(new[] { session.ExerciseIds[0], session.ExerciseIds[3] }, await PlanExerciseIdsAsync(session, session.OwnWorkoutId));
        await session.App.WithDbAsync(async context =>
        {
            var sets = await context.PlanExerciseSets.Where(set => set.PlanExercise.PlanWorkoutId == session.OwnWorkoutId).OrderBy(set => set.PlanExercise.Order).ToListAsync();
            Assert.Equal(new[] { 6, 10 }, sets.Select(set => set.TargetReps).ToArray());
        });
    }

    [Fact]
    public async Task The_routine_update_with_nothing_to_update_is_refused_and_the_workout_stays_open()
    {
        await using var session = await StartAsync();
        var workout = await StartOwnAsync(session);
        await CompleteFirstExerciseSetAsync(session, workout);

        using var refused = await FinishAsync(session, workout.GetProperty("id").GetInt32(), updateRoutine: true);
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(WorkoutMessages.RoutineUpdateNothing, await DetailAsync(refused));
        await session.App.WithDbAsync(async context =>
            Assert.Equal(FitTrack.Api.Entities.Enums.WorkoutLogStatus.InProgress, (await context.WorkoutLogs.SingleAsync()).Status));
    }

    [Fact]
    public async Task A_plan_can_be_edited_after_a_finished_workout_started_from_its_exercise()
    {
        await using var session = await StartAsync();
        var workout = await StartOwnAsync(session);
        await CompleteFirstExerciseSetAsync(session, workout);
        using var finished = await FinishAsync(session, workout.GetProperty("id").GetInt32(), updateRoutine: false);
        Assert.Equal(HttpStatusCode.OK, finished.StatusCode);

        object? body = null;
        await session.App.WithDbAsync(async context =>
        {
            var plan = await context.Plans
                .Include(item => item.Workouts).ThenInclude(item => item.Exercises).ThenInclude(item => item.Sets)
                .SingleAsync(item => item.Id == session.OwnPlanId);
            var kept = plan.Workouts.Single().Exercises.OrderBy(item => item.Order).First();
            body = new
            {
                name = plan.Name,
                description = plan.Description,
                splitTypeId = plan.SplitTypeId,
                workouts = new[]
                {
                    new
                    {
                        id = (int?)plan.Workouts.Single().Id,
                        name = plan.Workouts.Single().Name,
                        exercises = new[]
                        {
                            new
                            {
                                id = (int?)kept.Id,
                                exerciseId = kept.ExerciseId,
                                sets = kept.Sets.Select(set => new
                                {
                                    id = (int?)set.Id,
                                    setType = nameof(FitTrack.Api.Entities.Enums.SetType.Normal),
                                    targetReps = set.TargetReps,
                                    targetRepsMax = set.TargetRepsMax,
                                    targetRir = set.TargetRir,
                                    isUnilateral = set.IsUnilateral,
                                }).ToArray(),
                            },
                        },
                    },
                },
            };
        });

        using var edited = await SendAsync(session, HttpMethod.Put, $"{ApiRoutes.PersonalPlans}/{session.OwnPlanId}", body: body);
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        await session.App.WithDbAsync(async context =>
            Assert.Equal(1, await context.PlanExercises.CountAsync(item => item.PlanWorkoutId == session.OwnWorkoutId)));
    }
}
