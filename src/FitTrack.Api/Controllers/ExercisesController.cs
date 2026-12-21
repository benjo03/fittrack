using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Exercises;
using FitTrack.Api.Filters;
using FitTrack.Api.Services.Exercises;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

// Visibility and ownership rules live in the service: the caller is always the user of the token.
[ApiController]
[Authorize]
[Route(ApiRoutes.Exercises)]
public sealed class ExercisesController(IExerciseService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<ExerciseResponse>>> List(
        [FromQuery] PagedRequest paging,
        [FromQuery] ExerciseFilter filter,
        CancellationToken cancellationToken) =>
        await service.ListAsync(paging, filter, cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ExerciseResponse>> Get(int id, CancellationToken cancellationToken) =>
        await service.GetAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<ExerciseResponse>> Create(ExerciseRequest request, CancellationToken cancellationToken)
    {
        var created = await service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPost("custom")]
    [Authorize(Roles = AppRoles.Client)]
    public async Task<ActionResult<ExerciseResponse>> CreateCustom(ExerciseRequest request, CancellationToken cancellationToken)
    {
        var created = await service.CreateCustomAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<ExerciseResponse>> Update(int id, ExerciseRequest request, CancellationToken cancellationToken) =>
        await service.UpdateAsync(id, request, cancellationToken);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:int}/" + ImageConstants.ImageSuffix)]
    [TypeFilter(typeof(UploadSizeLimitFilter))]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<ExerciseResponse>> UploadImage(
        int id,
        [FromForm] ExerciseImageRequest request,
        CancellationToken cancellationToken) =>
        await service.SetImageAsync(id, request.File!, cancellationToken);

    [HttpGet("{id:int}/" + ImageConstants.ImageSuffix)]
    public async Task<IActionResult> GetImage(int id, CancellationToken cancellationToken)
    {
        var image = await service.GetImageAsync(id, cancellationToken);
        Response.Headers.XContentTypeOptions = ImageConstants.NoSniffHeaderValue;
        return File(image.Content, image.ContentType);
    }
}
