using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Payments;
using FitTrack.Api.Services.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

[ApiController]
[Authorize(Roles = AppRoles.Client)]
[Route(ApiRoutes.ClientPlans)]
public sealed class ClientPlansController(IClientPlanPaymentService service) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<PurchaseResponse>> Purchase(PurchaseRequest request, CancellationToken cancellationToken) =>
        await service.PurchaseAsync(request, cancellationToken);
}
