using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Entities;

public class CalorieRecommendation
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int RecommendedCalories { get; set; }
    public int MaintenanceCalories { get; set; }
    public GoalType GoalType { get; set; }
    public RecommenderPhase Phase { get; set; }
    public string Explanation { get; set; } = string.Empty;
    public int DataPointsUsed { get; set; }
    public DateTime GeneratedAt { get; set; }
}
