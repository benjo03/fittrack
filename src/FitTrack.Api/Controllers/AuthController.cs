using FitTrack.Api.Dtos.Auth;
using FitTrack.Api.Services.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

[ApiController]
[Authorize]
[Route("auth")]
public sealed class AuthController(
    IAuthService authService,
    IPasswordResetService passwordResetService) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("register/client")]
    public async Task<ActionResult<AuthResponse>> RegisterClient(RegisterClientRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await authService.RegisterClientAsync(request, cancellationToken));

    [AllowAnonymous]
    [HttpPost("register/trainer")]
    public async Task<ActionResult<AuthResponse>> RegisterTrainer(RegisterTrainerRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await authService.RegisterTrainerAsync(request, cancellationToken));

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest request, CancellationToken cancellationToken) =>
        await authService.LoginAsync(request, cancellationToken);

    [AllowAnonymous]
    [HttpPost("forgot-password")]
    public async Task<ActionResult<ForgotPasswordResponse>> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken) =>
        await passwordResetService.RequestCodeAsync(request, cancellationToken);

    [AllowAnonymous]
    [HttpPost("reset-password")]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        await passwordResetService.ResetAsync(request, cancellationToken);
        return NoContent();
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(cancellationToken);
        return NoContent();
    }
}
