using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.ClientPlans;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Payments;
using FitTrack.Api.Services.ClientPlans;
using FitTrack.Api.Services.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

[ApiController]
[Authorize]
[Route(ApiRoutes.ClientPlans)]
public sealed class ClientPlansController(
    IClientPlanPaymentService paymentService,
    IClientPlanService service,
    IClientPlanContentService contentService) : ControllerBase
{
    [HttpPost]
    [Authorize(Roles = AppRoles.Client)]
    public async Task<ActionResult<PurchaseResponse>> Purchase(PurchaseRequest request, CancellationToken cancellationToken) =>
        await paymentService.PurchaseAsync(request, cancellationToken);

    [HttpGet("mine")]
    [Authorize(Roles = AppRoles.Client)]
    public async Task<ActionResult<PagedResult<ClientPlanListItemResponse>>> ListMine(
        [FromQuery] PagedRequest paging,
        [FromQuery] ClientPlanFilter filter,
        CancellationToken cancellationToken) =>
        await service.ListMineAsync(paging, filter, cancellationToken);

    [HttpGet("requests")]
    [Authorize(Roles = AppRoles.Trainer)]
    public async Task<ActionResult<PagedResult<ClientPlanListItemResponse>>> ListRequests(
        [FromQuery] PagedRequest paging,
        [FromQuery] ClientPlanFilter filter,
        CancellationToken cancellationToken) =>
        await service.ListRequestsAsync(paging, filter, cancellationToken);

    [HttpGet]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<PagedResult<ClientPlanListItemResponse>>> ListAll(
        [FromQuery] PagedRequest paging,
        [FromQuery] ClientPlanFilter filter,
        CancellationToken cancellationToken) =>
        await service.ListAllAsync(paging, filter, cancellationToken);

    [HttpGet("{id:int}")]
    public async Task<ActionResult<ClientPlanDetailsResponse>> Get(int id, CancellationToken cancellationToken) =>
        await service.GetAsync(id, cancellationToken);

    [HttpGet("{id:int}/content")]
    [Authorize(Roles = AppRoles.Trainer)]
    public async Task<ActionResult<ClientPlanContentResponse>> GetContent(int id, CancellationToken cancellationToken) =>
        await contentService.GetAsync(id, cancellationToken);

    [HttpPut("{id:int}/content")]
    [Authorize(Roles = AppRoles.Trainer)]
    public async Task<ActionResult<ClientPlanContentResponse>> UpdateContent(
        int id,
        ClientPlanContentRequest request,
        CancellationToken cancellationToken) =>
        await contentService.UpdateAsync(id, request, cancellationToken);

    [HttpPost("{id:int}/accept")]
    [Authorize(Roles = AppRoles.Trainer)]
    public async Task<ActionResult<ClientPlanDetailsResponse>> Accept(int id, CancellationToken cancellationToken) =>
        await service.AcceptAsync(id, cancellationToken);

    [HttpPost("{id:int}/reject")]
    [Authorize(Roles = AppRoles.Trainer)]
    public async Task<ActionResult<ClientPlanDetailsResponse>> Reject(
        int id,
        ClientPlanReasonRequest request,
        CancellationToken cancellationToken) =>
        await service.RejectAsync(id, request, cancellationToken);

    [HttpPost("{id:int}/cancel")]
    public async Task<ActionResult<ClientPlanDetailsResponse>> Cancel(
        int id,
        ClientPlanReasonRequest request,
        CancellationToken cancellationToken) =>
        await service.CancelAsync(id, request, cancellationToken);

    [HttpPost("{id:int}/complete")]
    [Authorize(Roles = $"{AppRoles.Client},{AppRoles.Trainer}")]
    public async Task<ActionResult<ClientPlanDetailsResponse>> Complete(int id, CancellationToken cancellationToken) =>
        await service.CompleteAsync(id, cancellationToken);

    [HttpPost("{id:int}/review")]
    [Authorize(Roles = AppRoles.Client)]
    public async Task<ActionResult<ClientPlanDetailsResponse>> Review(
        int id,
        CreateReviewRequest request,
        CancellationToken cancellationToken) =>
        CreatedAtAction(nameof(Get), new { id }, await service.ReviewAsync(id, request, cancellationToken));
}
