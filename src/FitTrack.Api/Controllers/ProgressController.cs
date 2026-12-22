using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Progress;
using FitTrack.Api.Services.Progress;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

// A client sees only their own progress. The owner is always the user of the token.
[ApiController]
[Authorize(Roles = AppRoles.Client)]
[Route(ApiRoutes.Progress)]
public sealed class ProgressController(IProgressService service) : ControllerBase
{
    [HttpGet("weight")]
    public async Task<ActionResult<WeightProgressResponse>> Weight(
        [FromQuery] ProgressRangeRequest request,
        CancellationToken cancellationToken) =>
        await service.WeightAsync(request, cancellationToken);

    [HttpGet("volume")]
    public async Task<ActionResult<VolumeProgressResponse>> Volume(
        [FromQuery] ProgressRangeRequest request,
        CancellationToken cancellationToken) =>
        await service.VolumeAsync(request, cancellationToken);

    [HttpGet("records")]
    public async Task<ActionResult<PagedResult<ExerciseRecordResponse>>> Records(
        [FromQuery] PagedRequest paging,
        CancellationToken cancellationToken) =>
        await service.RecordsAsync(paging, cancellationToken);
}
