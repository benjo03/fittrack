using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Dashboard;
using FitTrack.Api.Services.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route(ApiRoutes.Dashboard)]
public sealed class DashboardController(IDashboardService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<DashboardResponse>> Get(
        [FromQuery] DashboardRequest request,
        CancellationToken cancellationToken) =>
        await service.GetAsync(request, cancellationToken);
}
