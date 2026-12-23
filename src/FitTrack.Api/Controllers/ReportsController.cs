using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Reports;
using FitTrack.Api.Services.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route(ApiRoutes.Reports)]
public sealed class ReportsController(IReportService service) : ControllerBase
{
    [HttpGet("revenue")]
    public async Task<ActionResult<RevenueReportResponse>> Revenue(
        [FromQuery] PagedRequest paging,
        [FromQuery] RevenueReportRequest request,
        CancellationToken cancellationToken) =>
        await service.GetRevenueAsync(paging, request, cancellationToken);

    [HttpGet("user-activity")]
    public async Task<ActionResult<UserActivityReportResponse>> UserActivity(
        [FromQuery] PagedRequest paging,
        [FromQuery] UserActivityReportRequest request,
        CancellationToken cancellationToken) =>
        await service.GetUserActivityAsync(paging, request, cancellationToken);
}
