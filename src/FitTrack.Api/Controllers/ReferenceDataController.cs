using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.ReferenceData;
using FitTrack.Api.Services.ReferenceData;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

// Every role reads the reference data (dropdowns), only the Admin changes it.
[ApiController]
[Authorize]
public abstract class ReferenceDataController(IReferenceDataService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<ReferenceDataResponse>>> List(
        [FromQuery] PagedRequest paging,
        [FromQuery, StringLength(FieldLengths.Name, ErrorMessage = ValidationMessages.SearchLength)] string? search,
        CancellationToken cancellationToken) =>
        await service.ListAsync(paging, search, cancellationToken);

    [HttpGet("all")]
    public async Task<ActionResult<IReadOnlyList<ReferenceDataOption>>> ListAll(CancellationToken cancellationToken) =>
        Ok(await service.ListAllAsync(cancellationToken));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ReferenceDataResponse>> Get(int id, CancellationToken cancellationToken) =>
        await service.GetAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<ReferenceDataResponse>> Create(ReferenceDataRequest request, CancellationToken cancellationToken)
    {
        var created = await service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<ReferenceDataResponse>> Update(int id, ReferenceDataRequest request, CancellationToken cancellationToken) =>
        await service.UpdateAsync(id, request, cancellationToken);

    [HttpDelete("{id:int}")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, cancellationToken);
        return NoContent();
    }
}

[Route(ApiRoutes.MuscleGroups)]
public sealed class MuscleGroupsController(IMuscleGroupService service) : ReferenceDataController(service);

[Route(ApiRoutes.EquipmentTypes)]
public sealed class EquipmentTypesController(IEquipmentTypeService service) : ReferenceDataController(service);

[Route(ApiRoutes.SplitTypes)]
public sealed class SplitTypesController(ISplitTypeService service) : ReferenceDataController(service);
