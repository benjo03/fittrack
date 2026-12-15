using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Entities;

public class PlanExerciseSet
{
    public int Id { get; set; }
    public int PlanExerciseId { get; set; }
    public PlanExercise PlanExercise { get; set; } = null!;
    public int Order { get; set; }
    public SetType SetType { get; set; }
    public int TargetReps { get; set; }
    public int? TargetRir { get; set; }
    public bool IsUnilateral { get; set; }
}
