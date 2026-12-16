using FitTrack.Api.Dtos.Auth;
using FitTrack.Api.Dtos.Users;
using FitTrack.Api.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

[ApiController]
[Authorize]
[Route("users/me")]
public sealed class UsersController(IUserService userService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<UserResponse>> Get(CancellationToken cancellationToken) =>
        await userService.GetCurrentAsync(cancellationToken);

    [HttpPut]
    public async Task<ActionResult<UserResponse>> Update(UpdateProfileRequest request, CancellationToken cancellationToken) =>
        await userService.UpdateProfileAsync(request, cancellationToken);

    [HttpPut("password")]
    public async Task<ActionResult<AuthResponse>> ChangePassword(ChangePasswordRequest request, CancellationToken cancellationToken) =>
        await userService.ChangePasswordAsync(request, cancellationToken);
}
