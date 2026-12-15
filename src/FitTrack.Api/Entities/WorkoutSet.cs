using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Entities;

public class WorkoutSet
{
    public int Id { get; set; }
    public int WorkoutLogExerciseId { get; set; }
    public WorkoutLogExercise WorkoutLogExercise { get; set; } = null!;
    public int Order { get; set; }
    public SetType SetType { get; set; }
    public decimal WeightKg { get; set; }
    public int? Reps { get; set; }
    public bool IsUnilateral { get; set; }
    public int? RepsLeft { get; set; }
    public int? RepsRight { get; set; }
    public int? Rir { get; set; }
    public DateTime? CompletedAt { get; set; }
}
