namespace FitTrack.Api.Entities;

public class PlanExercise
{
    public int Id { get; set; }
    public int PlanWorkoutId { get; set; }
    public PlanWorkout PlanWorkout { get; set; } = null!;
    public int ExerciseId { get; set; }
    public Exercise Exercise { get; set; } = null!;
    public int Order { get; set; }
    public ICollection<PlanExerciseSet> Sets { get; set; } = new List<PlanExerciseSet>();
}
