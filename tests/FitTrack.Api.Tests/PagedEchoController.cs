using FitTrack.Api.Dtos.Common;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Tests;

// Test-only controller, so a PagedRequest is bound exactly the way real list endpoints will bind it.
// MVC only discovers top-level public controllers, so it cannot be nested in a test class.
[ApiController]
[Route("test/paged")]
public sealed class PagedEchoController : ControllerBase
{
    [HttpGet]
    public IActionResult Get([FromQuery] PagedRequest request) =>
        Ok(new { request.Page, request.PageSize, request.Skip });
}
