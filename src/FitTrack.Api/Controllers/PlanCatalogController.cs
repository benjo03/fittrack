using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Plans;
using FitTrack.Api.Services.Plans;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

[ApiController]
[Authorize(Roles = $"{AppRoles.Client},{AppRoles.Admin}")]
[Route(ApiRoutes.PlanCatalog)]
public sealed class PlanCatalogController(IPlanCatalogService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<CatalogPlanResponse>>> List(
        [FromQuery] PagedRequest paging,
        [FromQuery] CatalogFilter filter,
        CancellationToken cancellationToken) =>
        await service.ListAsync(paging, filter, cancellationToken);
}
