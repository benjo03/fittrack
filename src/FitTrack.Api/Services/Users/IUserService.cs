using FitTrack.Api.Dtos.Auth;
using FitTrack.Api.Dtos.Users;

namespace FitTrack.Api.Services.Users;

public interface IUserService
{
    Task<UserResponse> GetCurrentAsync(CancellationToken cancellationToken);

    Task<UserResponse> UpdateProfileAsync(UpdateProfileRequest request, CancellationToken cancellationToken);

    Task<AuthResponse> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken cancellationToken);
}
