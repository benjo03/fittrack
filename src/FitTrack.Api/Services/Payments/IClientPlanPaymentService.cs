using FitTrack.Api.Dtos.Payments;

namespace FitTrack.Api.Services.Payments;

public interface IClientPlanPaymentService
{
    Task<PurchaseResponse> PurchaseAsync(PurchaseRequest request, CancellationToken cancellationToken);

    Task<PaymentStatusResponse> VerifyAsync(int paymentId, CancellationToken cancellationToken);

    Task HandleWebhookAsync(string payload, string? signatureHeader, CancellationToken cancellationToken);
}
