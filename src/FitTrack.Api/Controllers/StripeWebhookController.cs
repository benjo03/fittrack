using FitTrack.Api.Constants;
using FitTrack.Api.Services.Payments;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Controllers;

// The only anonymous method of this controller is the webhook: Stripe cannot log in. The call is trusted only after its signature is verified.
[ApiController]
[Authorize]
[Route(ApiRoutes.Payments)]
public sealed class StripeWebhookController(IClientPlanPaymentService service) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("webhook")]
    public async Task<IActionResult> Receive(CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body);
        var payload = await reader.ReadToEndAsync(cancellationToken);
        await service.HandleWebhookAsync(payload, Request.Headers[PaymentConstants.StripeSignatureHeader], cancellationToken);
        return Ok();
    }
}
