using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Dtos.Verification;

public sealed record TrainerVerificationResponse(
    int Id,
    string TrainerName,
    string Username,
    string Email,
    string? Bio,
    TrainerVerificationStatus Status,
    DateTime SubmittedAt,
    string? ReviewedByName,
    DateTime? ReviewedAt,
    string? RejectionReason);
