using FitTrack.Api.Dtos.Auth;

namespace FitTrack.Api.Services.Auth;

public interface IAuthService
{
    Task<AuthResponse> RegisterClientAsync(RegisterClientRequest request, CancellationToken cancellationToken);

    Task<AuthResponse> RegisterTrainerAsync(RegisterTrainerRequest request, CancellationToken cancellationToken);

    Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken);

    Task LogoutAsync(CancellationToken cancellationToken);
}
