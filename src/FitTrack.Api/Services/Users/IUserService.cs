using FitTrack.Api.Dtos.Auth;
using FitTrack.Api.Dtos.Users;
using FitTrack.Api.Services.Files;

namespace FitTrack.Api.Services.Users;

public interface IUserService
{
    Task<UserResponse> GetCurrentAsync(CancellationToken cancellationToken);

    Task<UserResponse> UpdateProfileAsync(UpdateProfileRequest request, CancellationToken cancellationToken);

    Task<UserResponse> SetProfileImageAsync(IFormFile file, CancellationToken cancellationToken);

    // Only the photo of the signed in user: nobody reads another user's photo through this call.
    Task<StoredImage> GetProfileImageAsync(CancellationToken cancellationToken);

    Task<AuthResponse> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken);
}
