using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Plans;
using FitTrack.Api.Services.Plans;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

[ApiController]
[Authorize(Roles = $"{AppRoles.Client},{AppRoles.Admin}")]
[Route(ApiRoutes.Trainers)]
public sealed class TrainersController(ITrainerProfileService service) : ControllerBase
{
    [HttpGet("{id:int}")]
    public async Task<ActionResult<TrainerProfileResponse>> Get(int id, CancellationToken cancellationToken) =>
        await service.GetAsync(id, cancellationToken);
}
