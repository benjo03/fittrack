using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Dtos.Workouts;

public sealed record WorkoutResponse(
    int Id,
    string Name,
    WorkoutLogStatus Status,
    DateTime StartedAt,
    DateTime? EndedAt,
    int? ClientPlanId,
    int? PlanWorkoutId,
    decimal VolumeKg,
    IReadOnlyList<WorkoutExerciseResponse> Exercises,
    IReadOnlyList<RoutineUpdateOptionResponse> RoutineUpdateOptions,
    bool IsForgotten);

// One net swap that the routine of an own plan can take over: the exercise the plan has now and the one in the workout.
public sealed record RoutineUpdateOptionResponse(string PlanExerciseName, string WorkoutExerciseName);

// Targets are the plan's set targets for this exercise (empty for an exercise that is not in the plan workout).
public sealed record WorkoutExerciseResponse(
    int Id,
    int ExerciseId,
    string ExerciseName,
    string MuscleGroupName,
    string? ImageUrl,
    int Order,
    IReadOnlyList<WorkoutSetResponse> Sets,
    IReadOnlyList<PlanTargetResponse> Targets,
    PreviousPerformanceResponse? Previous);

// The completed sets of the last finished workout with this exercise, and the range outside which a weight is
// unusual (both null without enough history). Set only while the workout is in progress.
public sealed record PreviousPerformanceResponse(
    IReadOnlyList<PreviousSetResponse> Sets,
    decimal? MinUsualWeightKg,
    decimal? MaxUsualWeightKg);

public sealed record PreviousSetResponse(
    SetType SetType,
    decimal WeightKg,
    int? Reps,
    bool IsUnilateral,
    int? RepsLeft,
    int? RepsRight);

public sealed record WorkoutSetResponse(
    int Id,
    int Order,
    SetType SetType,
    decimal WeightKg,
    int? Reps,
    bool IsUnilateral,
    int? RepsLeft,
    int? RepsRight,
    int? Rir,
    DateTime? CompletedAt,
    IReadOnlyList<RecordType> Records);

public sealed record PlanTargetResponse(
    int Order,
    SetType SetType,
    int TargetReps,
    int? TargetRepsMax,
    int? TargetRir,
    bool IsUnilateral);
