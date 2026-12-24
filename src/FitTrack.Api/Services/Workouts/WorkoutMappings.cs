using FitTrack.Api.Dtos.Workouts;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Exercises;

namespace FitTrack.Api.Services.Workouts;

// Mapping only: it never queries. Exercise and MuscleGroup of every exercise and the sets must be loaded.
public static class WorkoutMappings
{
    public static WorkoutResponse ToResponse(WorkoutLog log, IReadOnlyDictionary<int, IReadOnlyList<PlanTargetResponse>> targets,
        IReadOnlyList<RoutineUpdateOptionResponse> routineOptions, bool isForgotten,
        IReadOnlyDictionary<int, PreviousPerformanceResponse> previous,
        IReadOnlyDictionary<int, IReadOnlyList<RecordType>> records) => new(
        log.Id,
        log.Name,
        log.Status,
        log.StartedAt,
        log.EndedAt,
        log.ClientPlanId,
        log.PlanWorkoutId,
        WorkoutVolume.Of(log.Exercises.SelectMany(exercise => exercise.Sets)),
        log.Exercises
            .OrderBy(exercise => exercise.Order)
            .Select(exercise => new WorkoutExerciseResponse(
                exercise.Id,
                exercise.ExerciseId,
                exercise.Exercise.Name,
                exercise.Exercise.MuscleGroup.Name,
                ExerciseMappings.ImageUrl(exercise.ExerciseId, exercise.Exercise.ImagePath),
                exercise.Order,
                exercise.Sets.OrderBy(set => set.Order).Select(set => ToResponse(set, records)).ToList(),
                targets.GetValueOrDefault(exercise.ExerciseId) ?? [],
                previous.GetValueOrDefault(exercise.ExerciseId)))
            .ToList(),
        routineOptions,
        isForgotten);

    private static WorkoutSetResponse ToResponse(WorkoutSet set, IReadOnlyDictionary<int, IReadOnlyList<RecordType>> records) => new(
        set.Id,
        set.Order,
        set.SetType,
        set.WeightKg,
        set.Reps,
        set.IsUnilateral,
        set.RepsLeft,
        set.RepsRight,
        set.Rir,
        set.CompletedAt,
        records.GetValueOrDefault(set.Id) ?? []);
}
