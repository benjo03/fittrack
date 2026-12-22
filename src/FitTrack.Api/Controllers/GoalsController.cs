using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Health;
using FitTrack.Api.Filters;
using FitTrack.Api.Services.Health;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

// Only clients have a goal. The owner is always the user of the token.
[ApiController]
[Authorize(Roles = AppRoles.Client)]
[Route(ApiRoutes.Goals)]
public sealed class GoalsController(IGoalService service) : ControllerBase
{
    [HttpGet("current")]
    public async Task<ActionResult<GoalResponse>> GetCurrent(CancellationToken cancellationToken)
    {
        var current = await service.GetCurrentAsync(cancellationToken);
        return current is null ? NoContent() : current;
    }

    [HttpGet]
    public async Task<ActionResult<PagedResult<GoalResponse>>> History([FromQuery] PagedRequest paging, CancellationToken cancellationToken) =>
        await service.HistoryAsync(paging, cancellationToken);

    [HttpPut("current")]
    [ServiceFilter(typeof(RefreshRecommendationFilter))]
    public async Task<ActionResult<GoalResponse>> SetCurrent(SetGoalRequest request, CancellationToken cancellationToken) =>
        await service.SetCurrentAsync(request, cancellationToken);
}
