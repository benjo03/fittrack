using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Health;
using FitTrack.Api.Dtos.TrainerClients;
using FitTrack.Api.Services.TrainerClients;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

[ApiController]
[Authorize(Roles = AppRoles.Trainer)]
[Route(ApiRoutes.TrainerClients)]
public sealed class TrainerClientsController(ITrainerClientService service) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<TrainerClientResponse>>> List(
        [FromQuery] PagedRequest paging,
        [FromQuery] TrainerClientFilter filter,
        CancellationToken cancellationToken) =>
        await service.ListAsync(paging, filter, cancellationToken);

    [HttpGet("{clientId:int}")]
    public async Task<ActionResult<TrainerClientResponse>> Get(int clientId, CancellationToken cancellationToken) =>
        await service.GetAsync(clientId, cancellationToken);

    [HttpGet("{clientId:int}/health-logs")]
    public async Task<ActionResult<PagedResult<HealthLogResponse>>> ListHealthLogs(
        int clientId,
        [FromQuery] PagedRequest paging,
        [FromQuery] HealthLogFilter filter,
        CancellationToken cancellationToken) =>
        await service.ListHealthLogsAsync(clientId, paging, filter, cancellationToken);
}
