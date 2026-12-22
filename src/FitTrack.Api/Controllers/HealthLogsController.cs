using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Health;
using FitTrack.Api.Filters;
using FitTrack.Api.Services.Health;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

// Only clients keep a health log. The owner is always the user of the token.
[ApiController]
[Authorize(Roles = AppRoles.Client)]
[Route(ApiRoutes.HealthLogs)]
public sealed class HealthLogsController(IHealthLogService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<HealthLogResponse>>> List(
        [FromQuery] PagedRequest paging,
        [FromQuery] HealthLogFilter filter,
        CancellationToken cancellationToken) =>
        await service.ListAsync(paging, filter, cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<HealthLogResponse>> Get(int id, CancellationToken cancellationToken) =>
        await service.GetAsync(id, cancellationToken);

    [HttpPost]
    [ServiceFilter(typeof(RefreshRecommendationFilter))]
    public async Task<ActionResult<HealthLogResponse>> Create(HealthLogRequest request, CancellationToken cancellationToken) =>
        StatusCode(StatusCodes.Status201Created, await service.CreateAsync(request, cancellationToken));

    [HttpPut("{id:int}")]
    [ServiceFilter(typeof(RefreshRecommendationFilter))]
    public async Task<ActionResult<HealthLogResponse>> Update(int id, HealthLogRequest request, CancellationToken cancellationToken) =>
        await service.UpdateAsync(id, request, cancellationToken);

    [HttpDelete("{id:int}")]
    [ServiceFilter(typeof(RefreshRecommendationFilter))]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
