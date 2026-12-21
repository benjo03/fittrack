using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Users;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Services.Users;

public static class UserMappings
{
    public static UserResponse ToResponse(this User user, string role, TrainerVerificationStatus? verificationStatus) =>
        new(
            user.Username,
            user.Email,
            user.FirstName,
            user.LastName,
            user.PhoneNumber,
            user.Gender,
            user.DateOfBirth,
            user.HeightCm,
            user.Bio,
            role,
            verificationStatus,
            ImageUrl(user.ProfileImagePath));

    // The file name changes with every upload, so the address changes and clients drop their cached bytes.
    public static string? ImageUrl(string? imagePath) =>
        imagePath is null
            ? null
            : $"{ApiRoutes.Users}/{ApiRoutes.Me}/{ImageConstants.ImageSuffix}?v={Path.GetFileNameWithoutExtension(imagePath)}";

    public static AdminUserResponse ToAdminResponse(this UserAccount account) =>
        new(
            account.User.Id,
            account.User.Username,
            account.User.FirstName,
            account.User.LastName,
            account.User.Email,
            account.User.PhoneNumber,
            account.User.Bio,
            account.Role,
            account.User.IsActive,
            account.User.CreatedAt,
            account.VerificationStatus);
}
