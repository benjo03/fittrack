namespace FitTrack.Api.Dtos.Plans;

// A row of the trainer's own plan list: counts only, never the nested tree.
public sealed record PlanListItemResponse(
    int Id,
    string Name,
    string SplitTypeName,
    int DurationWeeks,
    decimal Price,
    string? ImageUrl,
    bool IsPublished,
    int WorkoutCount,
    int ActiveClientCount,
    double? AverageRating,
    int ReviewCount,
    DateTime CreatedAt);
