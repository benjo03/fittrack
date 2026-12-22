using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Dtos.Recommendations;

public enum RecommendationStatus
{
    Ready,
    ProfileIncomplete,
    NoWeight,
}

public sealed record RecommendationFactor(string Text, int Kcal);

public sealed record RecommendationResponse
{
    public required RecommendationStatus Status { get; init; }
    public IReadOnlyList<string> MissingFields { get; init; } = [];
    public int? RecommendedCalories { get; init; }
    public int? MaintenanceCalories { get; init; }
    public GoalType? GoalType { get; init; }
    public RecommenderPhase? Phase { get; init; }
    public string? Explanation { get; init; }
    public IReadOnlyList<RecommendationFactor> Factors { get; init; } = [];
    public int DataPointsUsed { get; init; }
    public DateOnly? RealisticDate { get; init; }
    public DateTime? GeneratedAt { get; init; }
}
