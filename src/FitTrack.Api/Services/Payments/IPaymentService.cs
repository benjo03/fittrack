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

// A refund the provider has made. AmountMinor is in the smallest currency unit.
public sealed record RefundInfo(string Id, long AmountMinor);

public sealed record CreatePaymentIntentRequest(decimal Amount, string Currency, int ClientPlanId, int PaymentId);

// The provider behind payments. Everything above this interface is provider independent.
public interface IPaymentService
{
    Task<PaymentIntentInfo> CreateIntentAsync(CreatePaymentIntentRequest request, CancellationToken cancellationToken);

    Task<PaymentIntentInfo> GetIntentAsync(string externalId, CancellationToken cancellationToken);

    Task<PaymentIntentInfo> CancelIntentAsync(string externalId, CancellationToken cancellationToken);

    // Gives money back for a paid intent. The idempotency key must be the same on every retry of the same refund:
    // a repeated call, also one after a lost answer, returns the refund that already exists instead of a second one.
    Task<RefundInfo> RefundAsync(string externalId, long amountMinor, string idempotencyKey, CancellationToken cancellationToken);

    // Verifies the signature of a webhook call. Returns the paid intent for a success event and null for every
    // other event type. Throws BusinessException when the secret is missing or the signature is wrong.
    PaymentIntentInfo? ReadSucceededEvent(string payload, string? signatureHeader);
}
