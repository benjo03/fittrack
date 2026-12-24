using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Entities;

public class WorkoutLog
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int? ClientPlanId { get; set; }
    public ClientPlan? ClientPlan { get; set; }
    public int? PlanWorkoutId { get; set; }
    public PlanWorkout? PlanWorkout { get; set; }
    public string Name { get; set; } = string.Empty;
    public WorkoutLogStatus Status { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? EndedAt { get; set; }
    // "Original" is the end the system would have recorded without the correction; both stay null for an uncorrected end.
    public DateTime? OriginalEndedAt { get; set; }
    public DateTime? EndAdjustedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public ICollection<WorkoutLogExercise> Exercises { get; set; } = new List<WorkoutLogExercise>();
}
