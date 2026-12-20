using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Verification;
using FitTrack.Api.Services.Verification;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route(ApiRoutes.TrainerVerifications)]
public sealed class TrainerVerificationsController(ITrainerVerificationService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<TrainerVerificationResponse>>> List(
        [FromQuery] PagedRequest paging,
        [FromQuery] TrainerVerificationFilter filter,
        CancellationToken cancellationToken) =>
        await service.ListAsync(paging, filter, cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<TrainerVerificationResponse>> Get(int id, CancellationToken cancellationToken) =>
        await service.GetAsync(id, cancellationToken);

    [HttpPost("{id:int}/verify")]
    public async Task<ActionResult<TrainerVerificationResponse>> Verify(int id, CancellationToken cancellationToken) =>
        await service.VerifyAsync(id, cancellationToken);

    [HttpPost("{id:int}/reject")]
    public async Task<ActionResult<TrainerVerificationResponse>> Reject(
        int id,
        RejectTrainerRequest request,
        CancellationToken cancellationToken) =>
        await service.RejectAsync(id, request, cancellationToken);
}
