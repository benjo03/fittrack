using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Payments;
using FitTrack.Api.Services.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

[ApiController]
[Authorize(Roles = AppRoles.Client)]
[Route(ApiRoutes.Payments)]
public sealed class PaymentsController(IClientPlanPaymentService service) : ControllerBase
{
    [HttpPost("{id:int}/verify")]
    public async Task<ActionResult<PaymentStatusResponse>> Verify(int id, CancellationToken cancellationToken) =>
        await service.VerifyAsync(id, cancellationToken);
}
