using System.Globalization;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Plans;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Plans;

// The nested content of a plan (workouts, exercises, sets) and the checks around it, shared by the plans of
// trainers and the own plans of clients. It only changes tracked entities; the caller saves.
public sealed class PlanContentSynchronizer(FitTrackDbContext context)
{
    // Everything is new here, so an id in the request is refused.
    public void AddWorkouts(Plan plan, IReadOnlyList<PlanWorkoutRequest> workouts)
    {
        for (var index = 0; index < workouts.Count; index++)
        {
            if (workouts[index].Id is not null)
            {
                throw UnknownItem($"{PlanMessages.WorkoutsField}[{index}].id");
            }

            SyncWorkout(plan, existing: null, workouts[index], index);
        }
    }

    public async Task EnsureSplitTypeExistsAsync(int splitTypeId, CancellationToken cancellationToken)
    {
        if (!await context.SplitTypes.AnyAsync(item => item.Id == splitTypeId, cancellationToken))
        {
            throw new BusinessException(
                ErrorMessages.BadRequest,
                new Dictionary<string, string[]> { [PlanMessages.SplitTypeField] = [PlanMessages.SplitTypeMissing] });
        }
    }

    // Every exercise must be visible to the user: a catalog exercise or the user's own custom one.
    public async Task EnsureExercisesAvailableAsync(IReadOnlyList<PlanWorkoutRequest> workouts, int userId, CancellationToken cancellationToken)
    {
        var requested = workouts.SelectMany(workout => workout.Exercises).Select(exercise => exercise.ExerciseId).Distinct().ToList();
        var available = (await context.Exercises
            .Where(exercise => requested.Contains(exercise.Id) && !exercise.IsDeleted && (!exercise.IsCustom || exercise.CreatedById == userId))
            .Select(exercise => exercise.Id)
            .ToListAsync(cancellationToken)).ToHashSet();

        var errors = new Dictionary<string, string[]>();
        for (var workoutIndex = 0; workoutIndex < workouts.Count; workoutIndex++)
        {
            var exercises = workouts[workoutIndex].Exercises;
            for (var exerciseIndex = 0; exerciseIndex < exercises.Count; exerciseIndex++)
            {
                if (!available.Contains(exercises[exerciseIndex].ExerciseId))
                {
                    errors[$"{PlanMessages.WorkoutsField}[{workoutIndex}].exercises[{exerciseIndex}].{PlanMessages.ExerciseIdField}"] =
                        [PlanMessages.ExerciseMissing];
                }
            }
        }

        if (errors.Count > 0)
        {
            throw new BusinessException(ErrorMessages.BadRequest, errors);
        }
    }

    public async Task SyncWorkoutsAsync(Plan plan, List<PlanWorkoutRequest> requests, CancellationToken cancellationToken)
    {
        var existing = plan.Workouts.ToDictionary(workout => workout.Id);
        var previousExerciseIds = plan.Workouts
            .SelectMany(workout => workout.Exercises)
            .ToDictionary(item => item.Id, item => item.ExerciseId);
        var used = new HashSet<int>();

        for (var index = 0; index < requests.Count; index++)
        {
            var request = requests[index];
            PlanWorkout? current = null;
            if (request.Id is { } workoutId && (!existing.TryGetValue(workoutId, out current) || !used.Add(workoutId)))
            {
                throw UnknownItem($"{PlanMessages.WorkoutsField}[{index}].id");
            }

            SyncWorkout(plan, current, request, index);
        }

        // Only the workouts of an own plan offer to write their exercises back into it.
        if (plan.OwnerClientId is not null)
        {
            await UnlinkActiveWorkoutsAsync(plan, previousExerciseIds, cancellationToken);
        }

        var removed = plan.Workouts.Where(workout => workout.Id != 0 && !used.Contains(workout.Id)).ToList();
        if (removed.Count == 0)
        {
            return;
        }

        var removedIds = removed.Select(workout => workout.Id).ToList();
        var loggedId = await context.WorkoutLogs
            .Where(log => log.PlanWorkoutId != null && removedIds.Contains(log.PlanWorkoutId.Value))
            .Select(log => log.PlanWorkoutId)
            .FirstOrDefaultAsync(cancellationToken);

        if (loggedId is { } blockedId)
        {
            var name = removed.Single(workout => workout.Id == blockedId).Name;
            throw new ConflictException(string.Format(CultureInfo.InvariantCulture, PlanMessages.WorkoutInUseFormat, name));
        }

        context.PlanWorkouts.RemoveRange(removed);
    }

    // A workout in progress that still holds the replaced exercise loses its link to the plan row. Otherwise
    // finishing it would offer to put the old exercise back, as if the client had swapped it. Finished workouts and
    // rows the client already swapped keep their link.
    private async Task UnlinkActiveWorkoutsAsync(
        Plan plan,
        Dictionary<int, int> previousExerciseIds,
        CancellationToken cancellationToken)
    {
        var replacedIds = plan.Workouts
            .SelectMany(workout => workout.Exercises)
            .Where(item => previousExerciseIds.TryGetValue(item.Id, out var previous) && previous != item.ExerciseId)
            .Select(item => item.Id)
            .ToList();
        if (replacedIds.Count == 0)
        {
            return;
        }

        var rows = await context.WorkoutLogExercises
            .Where(row => row.PlanExerciseId != null
                && replacedIds.Contains(row.PlanExerciseId.Value)
                && row.WorkoutLog.Status == WorkoutLogStatus.InProgress)
            .ToListAsync(cancellationToken);
        foreach (var row in rows.Where(row => row.ExerciseId == previousExerciseIds[row.PlanExerciseId!.Value]))
        {
            row.PlanExerciseId = null;
        }
    }

    // Writes one workout from its request. With existing == null a new workout is added, otherwise it is changed in place.
    private void SyncWorkout(Plan plan, PlanWorkout? existing, PlanWorkoutRequest request, int index)
    {
        var workout = existing ?? new PlanWorkout();
        if (existing is null)
        {
            plan.Workouts.Add(workout);
        }

        workout.Name = request.Name;
        workout.Order = index + 1;

        var currentExercises = workout.Exercises.ToDictionary(exercise => exercise.Id);
        var used = new HashSet<int>();
        for (var exerciseIndex = 0; exerciseIndex < request.Exercises.Count; exerciseIndex++)
        {
            var exerciseRequest = request.Exercises[exerciseIndex];
            var path = $"{PlanMessages.WorkoutsField}[{index}].exercises[{exerciseIndex}]";
            PlanExercise? current = null;
            if (exerciseRequest.Id is { } itemId && (!currentExercises.TryGetValue(itemId, out current) || !used.Add(itemId)))
            {
                throw UnknownItem($"{path}.id");
            }

            SyncExercise(workout, current, exerciseRequest, exerciseIndex, path);
        }

        context.PlanExercises.RemoveRange(workout.Exercises.Where(exercise => exercise.Id != 0 && !used.Contains(exercise.Id)).ToList());
    }

    private void SyncExercise(PlanWorkout workout, PlanExercise? existing, PlanExerciseRequest request, int index, string path)
    {
        var item = existing ?? new PlanExercise();
        if (existing is null)
        {
            workout.Exercises.Add(item);
        }

        item.ExerciseId = request.ExerciseId;
        item.Order = index + 1;

        var currentSets = item.Sets.ToDictionary(set => set.Id);
        var used = new HashSet<int>();
        for (var setIndex = 0; setIndex < request.Sets.Count; setIndex++)
        {
            var setRequest = request.Sets[setIndex];
            PlanExerciseSet? current = null;
            if (setRequest.Id is { } setId && (!currentSets.TryGetValue(setId, out current) || !used.Add(setId)))
            {
                throw UnknownItem($"{path}.sets[{setIndex}].id");
            }

            var set = current ?? new PlanExerciseSet();
            if (current is null)
            {
                item.Sets.Add(set);
            }

            set.Order = setIndex + 1;
            set.SetType = setRequest.SetType;
            set.TargetReps = setRequest.TargetReps;
            set.TargetRepsMax = setRequest.TargetRepsMax;
            set.TargetRir = setRequest.TargetRir;
            set.IsUnilateral = setRequest.IsUnilateral;
        }

        context.PlanExerciseSets.RemoveRange(item.Sets.Where(set => set.Id != 0 && !used.Contains(set.Id)).ToList());
    }

    private static BusinessException UnknownItem(string field) =>
        new(ErrorMessages.BadRequest, new Dictionary<string, string[]> { [field] = [PlanMessages.UnknownItem] });
}
