namespace FitTrack.Api.Dtos.Plans;

// A card of the client catalog. AverageRating is null while the plan has no reviews.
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
    DateTime CreatedAt);
