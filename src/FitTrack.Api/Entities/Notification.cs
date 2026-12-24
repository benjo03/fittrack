using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Entities;

public class Notification
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public NotificationType Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ReadAt { get; set; }

    // The record the notification is about (a ClientPlan, a TrainerVerification or a WorkoutLog, by Type). No foreign key.
    public int? TargetId { get; set; }
}
