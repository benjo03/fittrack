using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.News;
using FitTrack.Api.Filters;
using FitTrack.Api.Services.News;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

// Everyone signed in reads; only the Admin writes. Visibility of scheduled items is decided in the service.
[ApiController]
[Authorize]
[Route(ApiRoutes.News)]
public sealed class NewsController(INewsService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<NewsListItemResponse>>> List(
        [FromQuery] PagedRequest paging,
        [FromQuery] NewsFilter filter,
        CancellationToken cancellationToken) =>
        await service.ListAsync(paging, filter, cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<NewsResponse>> Get(int id, CancellationToken cancellationToken) =>
        await service.GetAsync(id, cancellationToken);

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<NewsResponse>> Create(NewsRequest request, CancellationToken cancellationToken)
    {
        var created = await service.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpPut("{id:int}")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<NewsResponse>> Update(int id, NewsRequest request, CancellationToken cancellationToken) =>
        await service.UpdateAsync(id, request, cancellationToken);

    [HttpDelete("{id:int}")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        await service.DeleteAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("{id:int}/" + ImageConstants.ImageSuffix)]
    [Authorize(Roles = AppRoles.Admin)]
    [TypeFilter(typeof(UploadSizeLimitFilter))]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<NewsResponse>> UploadImage(
        int id,
        [FromForm] NewsImageRequest request,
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
