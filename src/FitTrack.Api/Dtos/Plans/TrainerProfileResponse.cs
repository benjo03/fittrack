namespace FitTrack.Api.Dtos.Plans;

// The public profile of a verified, active trainer. It carries no e-mail, phone number or username.
// AverageRating is null while none of the trainer's plans has a review.
public sealed record TrainerProfileResponse(
    string Name,
    string? Bio,
    double? AverageRating,
    int ReviewCount,
    int PublishedPlanCount);
