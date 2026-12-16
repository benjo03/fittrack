using FitTrack.Api.Dtos.Auth;

namespace FitTrack.Api.Services.Auth;

public interface IPasswordResetService
{
    Task<ForgotPasswordResponse> RequestCodeAsync(ForgotPasswordRequest request, CancellationToken cancellationToken);

    Task ResetAsync(ResetPasswordRequest request, CancellationToken cancellationToken);
}
