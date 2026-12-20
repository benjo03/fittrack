using FitTrack.Api.Dtos.Plans;

namespace FitTrack.Api.Dtos.PersonalPlans;

// A row of the list: counts only, never the nested tree. Id is only for calls and is never shown.
public sealed record PersonalPlanListItemResponse(
    int Id,
    string Name,
    string SplitTypeName,
    int WorkoutCount,
    DateTime CreatedAt);

// The whole plan with its workouts, exercises and sets (the same nested responses as a trainer plan).
public sealed record PersonalPlanResponse(
    int Id,
    string Name,
    string? Description,
    int SplitTypeId,
    string SplitTypeName,
    DateTime CreatedAt,
    IReadOnlyList<PlanWorkoutResponse> Workouts);
