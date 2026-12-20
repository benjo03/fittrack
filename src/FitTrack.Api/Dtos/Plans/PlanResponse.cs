using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Dtos.Plans;

// One shape for both views of a plan. The owner and the admin get the full tree: every workout carries
// its Exercises with their sets. Everyone else gets a preview (IsPreview = true): each workout has only its
// name, ExerciseCount and its exercises (name, muscle group, image) without sets: Sets is null, so no reps, RIR or
// set types are sent. ActiveClientCount (open purchases) is only filled in the full view. ImageUrl is null: plans
// have no image upload yet. IsPaid is true for a client who has paid an open purchase of this plan. TrainerId is only for calls to the trainer profile and is never shown.
public sealed record PlanResponse(
    int Id,
    string Name,
    string? Description,
    int SplitTypeId,
    string SplitTypeName,
    int DurationWeeks,
    decimal Price,
    string? ImageUrl,
    int TrainerId,
    string TrainerName,
    bool IsPublished,
    bool IsPreview,
    double? AverageRating,
    int ReviewCount,
    bool IsPaid,
    int? ActiveClientCount,
    DateTime CreatedAt,
    IReadOnlyList<PlanWorkoutResponse> Workouts);

public sealed record PlanWorkoutResponse(
    int Id,
    string Name,
    int Order,
    int ExerciseCount,
    IReadOnlyList<PlanExerciseResponse>? Exercises);

public sealed record PlanExerciseResponse(
    int Id,
    int ExerciseId,
    string ExerciseName,
    string MuscleGroupName,
    string? ExerciseImageUrl,
    int Order,
    IReadOnlyList<PlanSetResponse>? Sets);

public sealed record PlanSetResponse(
    int Id,
    int Order,
    SetType SetType,
    // TargetReps is the lower limit; TargetRepsMax is the optional upper limit (null: a fixed number).
    int TargetReps,
    int? TargetRepsMax,
    int? TargetRir,
    bool IsUnilateral);
