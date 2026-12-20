using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Dtos.Users;

public sealed record AdminUserResponse(
    int Id,
    string Username,
    string FirstName,
    string LastName,
    string Email,
    string? PhoneNumber,
    string? Bio,
    string Role,
    bool IsActive,
    DateTime CreatedAt,
    TrainerVerificationStatus? TrainerVerificationStatus);
