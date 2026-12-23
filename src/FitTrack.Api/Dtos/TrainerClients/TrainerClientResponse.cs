namespace FitTrack.Api.Dtos.TrainerClients;

// A client of the trainer, in the list and on the details page. WeightChangeKg compares the latest weight with
// the first entry of the trend window; it is null when the window has no earlier entry than the latest one.
public sealed record TrainerClientResponse(
    int ClientId,
    string ClientName,
    IReadOnlyList<TrainerClientPlanResponse> Plans,
    decimal? LatestWeightKg,
    DateOnly? LatestWeightDate,
    decimal? WeightChangeKg,
    int UnreadMessageCount);

// A Confirmed plan of the client. Day and TotalDays come from the start and end date of the purchase.
public sealed record TrainerClientPlanResponse(
    int ClientPlanId,
    string PlanName,
    DateOnly StartDate,
    DateOnly EndDate,
    int Day,
    int TotalDays,
    int CompletedWorkoutCount);
