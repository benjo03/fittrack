namespace FitTrack.Api.Entities;

public class WorkoutLogExercise
{
    public int Id { get; set; }
    public int WorkoutLogId { get; set; }
    public WorkoutLog WorkoutLog { get; set; } = null!;
    public int ExerciseId { get; set; }
    public Exercise Exercise { get; set; } = null!;
    public int Order { get; set; }

    // The plan exercise this one was started from; null for an exercise added during the workout, and after that
    // plan exercise is deleted.
    public int? PlanExerciseId { get; set; }
    public ICollection<WorkoutSet> Sets { get; set; } = new List<WorkoutSet>();
}
