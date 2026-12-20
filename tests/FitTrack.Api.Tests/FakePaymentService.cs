using System.Collections.Concurrent;
using FitTrack.Api.Constants;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.Payments;

namespace FitTrack.Api.Tests;

// Stands in for Stripe: intents live in memory and a test "pays" one by hand.
internal sealed class FakePaymentService : IPaymentService
{
    public const string ValidSignature = "valid";

    private readonly ConcurrentDictionary<string, PaymentIntentInfo> _intents = new();
    private int _counter;

    public int CreateCalls { get; private set; }

    public int CancelCalls { get; private set; }

    public bool WebhookConfigured { get; set; } = true;

    // Calls that reached the provider, with the amount in the smallest unit and the idempotency key.
    public List<(string ExternalId, long AmountMinor, string Key)> Refunds { get; } = [];

    // Like the provider, the same key returns the refund that already exists.
    private readonly ConcurrentDictionary<string, RefundInfo> _refundsByKey = new();

    public bool RefundFails { get; set; }

    public Task<RefundInfo> RefundAsync(string externalId, long amountMinor, string idempotencyKey, CancellationToken cancellationToken)
    {
        if (RefundFails)
        {
            throw new BusinessException(PaymentMessages.ProviderUnavailable);
        }

        Refunds.Add((externalId, amountMinor, idempotencyKey));
        return Task.FromResult(_refundsByKey.GetOrAdd(idempotencyKey, key => new RefundInfo($"re_fake_{_refundsByKey.Count + 1}", amountMinor)));
    }

    public Task<PaymentIntentInfo> CreateIntentAsync(CreatePaymentIntentRequest request, CancellationToken cancellationToken)
    {
        CreateCalls++;
        var id = $"pi_fake_{Interlocked.Increment(ref _counter)}";
        var intent = new PaymentIntentInfo(
            id,
            PaymentIntentState.Open,
            StripePaymentService.ToMinorUnits(request.Amount),
            request.Currency,
            $"{id}_secret");
        _intents[id] = intent;
        return Task.FromResult(intent);
    }

    public Task<PaymentIntentInfo> GetIntentAsync(string externalId, CancellationToken cancellationToken) =>
        Task.FromResult(_intents[externalId]);

    public Task<PaymentIntentInfo> CancelIntentAsync(string externalId, CancellationToken cancellationToken)
    {
        CancelCalls++;
        var intent = _intents[externalId];
        if (intent.State is PaymentIntentState.Succeeded or PaymentIntentState.Canceled)
        {
            throw new BusinessException(PaymentMessages.ProviderUnavailable);
        }

        return Task.FromResult(_intents[externalId] = intent with { State = PaymentIntentState.Canceled });
    }

    // The payload of a fake webhook is the intent id, or "other" for an event type the API ignores.
    public PaymentIntentInfo? ReadSucceededEvent(string payload, string? signatureHeader)
    {
        if (!WebhookConfigured)
        {
            throw new BusinessException(PaymentMessages.WebhookNotConfigured);
        }

        if (signatureHeader != ValidSignature)
        {
            throw new BusinessException(PaymentMessages.WebhookSignatureInvalid);
        }

        return payload == "other" ? null : _intents.GetValueOrDefault(payload) ?? new PaymentIntentInfo(payload, PaymentIntentState.Succeeded, 0, "bam", null);
    }

    public void Pay(string externalId) =>
        _intents[externalId] = _intents[externalId] with { State = PaymentIntentState.Succeeded };

    public void ChangeAmount(string externalId, long amountMinor) =>
        _intents[externalId] = _intents[externalId] with { AmountMinor = amountMinor };
}
