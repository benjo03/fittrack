using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Entities;

public class TrainerVerification
{
    public int Id { get; set; }
    public int TrainerId { get; set; }
    public User Trainer { get; set; } = null!;
    public TrainerVerificationStatus Status { get; set; }
    public DateTime SubmittedAt { get; set; }
    public int? ReviewedById { get; set; }
    public User? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? RejectionReason { get; set; }
}
