using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Dtos.ClientPlans;

// One row of a list. Id is only for calls to the API and is never shown. Amount is what was charged; it is null
// while the purchase has no payment row. RefundedAmount is 0 until a refund happened.
public sealed record ClientPlanListItemResponse(
    int Id,
    string PlanName,
    string TrainerName,
    string ClientName,
    ClientPlanStatus Status,
    bool IsPaid,
    decimal Amount,
    string Currency,
    decimal RefundedAmount,
    DateOnly? StartDate,
    DateOnly? EndDate,
    DateTime CreatedAt);

public sealed record ClientPlanStatusChangeResponse(
    ClientPlanStatus FromStatus,
    ClientPlanStatus ToStatus,
    string ChangedByName,
    string ChangedByRole,
    DateTime ChangedAt,
    string? Reason);

public sealed record ClientPlanDetailsResponse(
    int Id,
    string PlanName,
    string TrainerName,
    string ClientName,
    ClientPlanStatus Status,
    bool IsPaid,
    decimal Amount,
    string Currency,
    decimal RefundedAmount,
    DateOnly? StartDate,
    DateOnly? EndDate,
    DateTime CreatedAt,
    string? CancellationReason,
    IReadOnlyList<ClientPlanStatusChangeResponse> History,
    IReadOnlyList<ClientPlanWorkoutResponse> Workouts);

// A workout of the client's personal copy, to start a logged workout from. Id is only for calls to the API.
// Workouts are listed only to the owning client while the plan is Confirmed; otherwise the list is empty.
public sealed record ClientPlanWorkoutResponse(int Id, string Name, int ExerciseCount);
