namespace FitTrack.Api.Services.Payments;

public enum PaymentIntentState
{
    Open,
    Succeeded,
    Canceled,
}

// AmountMinor is in the smallest currency unit. ClientSecret is only filled by calls that return it.
public sealed record PaymentIntentInfo(
    string Id,
    PaymentIntentState State,
    long AmountMinor,
    string Currency,
    string? ClientSecret);

public sealed record CreatePaymentIntentRequest(decimal Amount, string Currency, int ClientPlanId, int PaymentId);

// The provider behind payments. Everything above this interface is provider independent.
public interface IPaymentService
{
    Task<PaymentIntentInfo> CreateIntentAsync(CreatePaymentIntentRequest request, CancellationToken cancellationToken);

    Task<PaymentIntentInfo> GetIntentAsync(string externalId, CancellationToken cancellationToken);

    Task<PaymentIntentInfo> CancelIntentAsync(string externalId, CancellationToken cancellationToken);

    // Verifies the signature of a webhook call. Returns the paid intent for a success event and null for every
    // other event type. Throws BusinessException when the secret is missing or the signature is wrong.
    PaymentIntentInfo? ReadSucceededEvent(string payload, string? signatureHeader);
}
