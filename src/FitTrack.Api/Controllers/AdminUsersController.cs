using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Users;
using FitTrack.Api.Services.Users;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

// Management of other users. The integer id constraint keeps "users/me" with UsersController.
[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route(ApiRoutes.Users)]
public sealed class AdminUsersController(IAdminUserService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<AdminUserResponse>>> List(
        [FromQuery] PagedRequest paging,
        [FromQuery] AdminUserFilter filter,
        CancellationToken cancellationToken) =>
        await service.ListAsync(paging, filter, cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<AdminUserResponse>> Get(int id, CancellationToken cancellationToken) =>
        await service.GetAsync(id, cancellationToken);

    [HttpPut("{id:int}")]
    public async Task<ActionResult<AdminUserResponse>> Update(
        int id,
        AdminUpdateUserRequest request,
        CancellationToken cancellationToken) =>
        await service.UpdateAsync(id, request, cancellationToken);

    [HttpPut("{id:int}/password")]
    public async Task<IActionResult> ChangePassword(
        int id,
        AdminChangePasswordRequest request,
        CancellationToken cancellationToken)
    {
        await service.ChangePasswordAsync(id, request, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:int}/deactivate")]
    public async Task<ActionResult<AdminUserResponse>> Deactivate(int id, CancellationToken cancellationToken) =>
        await service.SetActiveAsync(id, isActive: false, cancellationToken);

    [HttpPost("{id:int}/activate")]
    public async Task<ActionResult<AdminUserResponse>> Activate(int id, CancellationToken cancellationToken) =>
        await service.SetActiveAsync(id, isActive: true, cancellationToken);
}
