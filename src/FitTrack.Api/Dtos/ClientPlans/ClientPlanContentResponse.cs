using FitTrack.Api.Dtos.Plans;

namespace FitTrack.Api.Dtos.ClientPlans;

public sealed record ClientPlanContentResponse(
    string PlanName,
    string ClientName,
    IReadOnlyList<PlanWorkoutResponse> Workouts);
