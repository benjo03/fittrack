using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Entities;

public class PlanExerciseSet
{
    public int Id { get; set; }
    public int PlanExerciseId { get; set; }
    public PlanExercise PlanExercise { get; set; } = null!;
    public int Order { get; set; }
    public SetType SetType { get; set; }
    // The lower rep limit of the set. On its own it is a fixed target (for example 8 reps).
    public int TargetReps { get; set; }

    // The optional upper rep limit. Null means a fixed number; otherwise the target is the range TargetReps to TargetRepsMax.
    public int? TargetRepsMax { get; set; }
    public int? TargetRir { get; set; }
    public bool IsUnilateral { get; set; }
}
