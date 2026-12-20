namespace FitTrack.Api.Dtos.Plans;

// A card of the client catalog. AverageRating is null while the plan has no reviews. IsPaid is true when the calling
// client has an open purchase of the plan with a completed payment.
public sealed record CatalogPlanResponse(
    int Id,
    string Name,
    string? Description,
    string SplitTypeName,
    int DurationWeeks,
    decimal Price,
    string? ImageUrl,
    int TrainerId,
    string TrainerName,
    int WorkoutCount,
    double? AverageRating,
    int ReviewCount,
    bool IsPaid,
    DateTime CreatedAt);
