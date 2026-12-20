using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Plans;
using FitTrack.Api.Services.Plans;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

// Ownership and the verified-trainer rule live in the service: the caller is always the user of the token.
[ApiController]
[Authorize]
[Route(ApiRoutes.Plans)]
public sealed class PlansController(IPlanService service) : ControllerBase
{
    [HttpGet]
    [Authorize(Roles = AppRoles.Trainer)]
    public async Task<ActionResult<PagedResult<PlanListItemResponse>>> ListMine(
        [FromQuery] PagedRequest paging,
        [FromQuery] PlanFilter filter,
        CancellationToken cancellationToken) =>
        await service.ListMineAsync(paging, filter, cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PlanResponse>> Get(int id, CancellationToken cancellationToken) =>
        await service.GetAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Roles = AppRoles.Trainer)]
    public async Task<ActionResult<PlanResponse>> Create(PlanRequest request, CancellationToken cancellationToken)
    {
        var created = await service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = AppRoles.Trainer)]
    public async Task<ActionResult<PlanResponse>> Update(int id, PlanRequest request, CancellationToken cancellationToken) =>
        await service.UpdateAsync(id, request, cancellationToken);

    [HttpPost("{id:int}/publish")]
    [Authorize(Roles = AppRoles.Trainer)]
    public async Task<ActionResult<PlanResponse>> Publish(int id, CancellationToken cancellationToken) =>
        await service.PublishAsync(id, cancellationToken);

    [HttpPost("{id:int}/unpublish")]
    [Authorize(Roles = AppRoles.Trainer)]
    public async Task<ActionResult<PlanResponse>> Unpublish(int id, CancellationToken cancellationToken) =>
        await service.UnpublishAsync(id, cancellationToken);

    [HttpDelete("{id:int}")]
    [Authorize(Roles = AppRoles.Trainer)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
