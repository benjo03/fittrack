using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.PersonalPlans;
using FitTrack.Api.Services.PersonalPlans;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

// The owner is always the user of the token. Trainers and the admin have no access to personal plans.
[ApiController]
[Authorize(Roles = AppRoles.Client)]
[Route(ApiRoutes.PersonalPlans)]
public sealed class PersonalPlansController(IPersonalPlanService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<PersonalPlanListItemResponse>>> List(
        [FromQuery] PagedRequest paging,
        [FromQuery] PersonalPlanFilter filter,
        CancellationToken cancellationToken) =>
        await service.ListAsync(paging, filter, cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<PersonalPlanResponse>> Get(int id, CancellationToken cancellationToken) =>
        await service.GetAsync(id, cancellationToken);

    [HttpPost]
    public async Task<ActionResult<PersonalPlanResponse>> Create(PersonalPlanRequest request, CancellationToken cancellationToken)
    {
        var created = await service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<PersonalPlanResponse>> Update(
        int id,
        PersonalPlanRequest request,
        CancellationToken cancellationToken) =>
        await service.UpdateAsync(id, request, cancellationToken);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}
