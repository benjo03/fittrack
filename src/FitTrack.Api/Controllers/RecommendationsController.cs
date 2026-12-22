using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Recommendations;
using FitTrack.Api.Services.Recommender;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

[ApiController]
[Authorize(Roles = AppRoles.Client)]
[Route(ApiRoutes.Recommendations)]
public sealed class RecommendationsController(IRecommendationService service) : ControllerBase
{
    [HttpGet("current")]
    public async Task<ActionResult<RecommendationResponse>> GetCurrent(CancellationToken cancellationToken) =>
        await service.GetCurrentAsync(cancellationToken);
}
