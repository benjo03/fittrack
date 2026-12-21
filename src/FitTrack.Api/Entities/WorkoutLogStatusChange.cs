using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Entities;

// Audit trail of a workout: one row per status change (who, when, from, to). Starting a workout writes no row.
public class WorkoutLogStatusChange
{
    public int Id { get; set; }
    public int WorkoutLogId { get; set; }
    public WorkoutLog WorkoutLog { get; set; } = null!;
    public WorkoutLogStatus FromStatus { get; set; }
    public WorkoutLogStatus ToStatus { get; set; }
    public int ChangedById { get; set; }
    public User ChangedBy { get; set; } = null!;
    public DateTime ChangedAt { get; set; }
    public string? Reason { get; set; }
}
