using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Dtos.Users;

public sealed record UserResponse(
    string Username,
    string Email,
    string FirstName,
    string LastName,
    string? PhoneNumber,
    Gender? Gender,
    DateOnly? DateOfBirth,
    int? HeightCm,
    string? Bio,
    string Role,
    TrainerVerificationStatus? TrainerVerificationStatus,
    string? ProfileImageUrl);
