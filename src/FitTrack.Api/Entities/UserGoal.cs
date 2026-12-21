using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Entities;

public class UserGoal
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public GoalType GoalType { get; set; }
    public bool IsCurrent { get; set; }
    public DateTime CreatedAt { get; set; }

    // Both are set or both are null; a Maintain goal has neither.
    public decimal? TargetWeightKg { get; set; }
    public DateOnly? TargetDate { get; set; }
}
