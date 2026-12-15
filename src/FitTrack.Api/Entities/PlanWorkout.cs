namespace FitTrack.Api.Entities;

public class PlanWorkout
{
    public int Id { get; set; }
    public int PlanId { get; set; }
    public Plan Plan { get; set; } = null!;
    public string Name { get; set; } = string.Empty;
    public int Order { get; set; }
    public ICollection<PlanExercise> Exercises { get; set; } = new List<PlanExercise>();
}
