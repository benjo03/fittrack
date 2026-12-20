using FitTrack.Api.Constants;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Options;
using Microsoft.Extensions.Options;
using Stripe;

namespace FitTrack.Api.Services.Payments;

// The only class that knows Stripe. Keys are never logged; a Stripe error is logged with its code and message.
public sealed class StripePaymentService : IPaymentService
{
    private readonly PaymentIntentService _intents;
    private readonly RefundService _refunds;
    private readonly PaymentOptions _options;
    private readonly ILogger<StripePaymentService> _logger;

    public StripePaymentService(
        IOptions<PaymentOptions> options,
        IHttpClientFactory httpClientFactory,
        ILogger<StripePaymentService> logger)
    {
        _options = options.Value;
        _logger = logger;
        var client = new StripeClient(
            _options.StripeSecretKey,
            httpClient: new SystemNetHttpClient(httpClientFactory.CreateClient(nameof(StripePaymentService))));
        _intents = new PaymentIntentService(client);
        _refunds = new RefundService(client);
    }

    public async Task<PaymentIntentInfo> CreateIntentAsync(CreatePaymentIntentRequest request, CancellationToken cancellationToken)
    {
        var createOptions = new PaymentIntentCreateOptions
        {
            Amount = ToMinorUnits(request.Amount),
            Currency = request.Currency,
            AutomaticPaymentMethods = new PaymentIntentAutomaticPaymentMethodsOptions { Enabled = true },
            Metadata = new Dictionary<string, string>
            {
                [PaymentConstants.ClientPlanMetadataKey] = request.ClientPlanId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                [PaymentConstants.PaymentMetadataKey] = request.PaymentId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            },
        };
        var requestOptions = new RequestOptions
        {
            // A database id alone repeats after a database reset and Stripe keeps keys for 24 hours, so a random part
            // keeps a new purchase from getting the answer of an old one. Network retries of this call reuse the key.
            IdempotencyKey = $"{PaymentConstants.IdempotencyKeyPrefix}{request.PaymentId}-{Guid.NewGuid():N}",
        };

        return await CallAsync(async () => ToInfo(await _intents.CreateAsync(createOptions, requestOptions, cancellationToken)));
    }

    public Task<PaymentIntentInfo> GetIntentAsync(string externalId, CancellationToken cancellationToken) =>
        CallAsync(async () => ToInfo(await _intents.GetAsync(externalId, cancellationToken: cancellationToken)));

    public Task<PaymentIntentInfo> CancelIntentAsync(string externalId, CancellationToken cancellationToken) =>
        CallAsync(async () => ToInfo(await _intents.CancelAsync(externalId, cancellationToken: cancellationToken)));

    public async Task<RefundInfo> RefundAsync(
        string externalId,
        long amountMinor,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        var createOptions = new RefundCreateOptions { PaymentIntent = externalId, Amount = amountMinor };
        var requestOptions = new RequestOptions { IdempotencyKey = idempotencyKey };

        try
        {
            return await CallAsync(async () =>
            {
                var refund = await _refunds.CreateAsync(createOptions, requestOptions, cancellationToken);
                return new RefundInfo(refund.Id, refund.Amount);
            });
        }
        catch (StripeAlreadyRefundedException)
        {
            // The key is forgotten after 24 hours. A refund that is already there counts as done: use it.
            var existing = await CallAsync(async () =>
            {
                var list = await _refunds.ListAsync(
                    new RefundListOptions { PaymentIntent = externalId },
                    cancellationToken: cancellationToken);
                return list.Data.FirstOrDefault(refund => refund.Status == PaymentConstants.RefundSucceededStatus);
            });
            return existing is null
                ? throw new BusinessException(PaymentMessages.ProviderUnavailable)
                : new RefundInfo(existing.Id, existing.Amount);
        }
    }

    public PaymentIntentInfo? ReadSucceededEvent(string payload, string? signatureHeader)
    {
        if (string.IsNullOrWhiteSpace(_options.StripeWebhookSecret))
        {
            throw new BusinessException(PaymentMessages.WebhookNotConfigured);
        }

        if (string.IsNullOrWhiteSpace(signatureHeader))
        {
            throw new BusinessException(PaymentMessages.WebhookSignatureInvalid);
        }

        Event stripeEvent;
        try
        {
            stripeEvent = EventUtility.ConstructEvent(
                payload,
                signatureHeader,
                _options.StripeWebhookSecret,
                throwOnApiVersionMismatch: false);
        }
        catch (StripeException)
        {
            throw new BusinessException(PaymentMessages.WebhookSignatureInvalid);
        }

        if (stripeEvent.Type != PaymentConstants.PaymentIntentSucceededEvent || stripeEvent.Data.Object is not PaymentIntent intent)
        {
            return null;
        }

        return ToInfo(intent);
    }

    public static long ToMinorUnits(decimal amount) =>
        decimal.ToInt64(decimal.Round(amount * PaymentConstants.MinorUnitsPerUnit, 0, MidpointRounding.AwayFromZero));

    private async Task<T> CallAsync<T>(Func<Task<T>> call)
    {
        try
        {
            return await call();
        }
        catch (StripeException exception) when (exception.StripeError?.Code == PaymentConstants.ChargeAlreadyRefundedCode)
        {
            throw new StripeAlreadyRefundedException();
        }
        catch (StripeException exception)
        {
            _logger.LogError(
                "Stripe call failed with status {StatusCode}, code {Code}: {Message}",
                (int)exception.HttpStatusCode,
                exception.StripeError?.Code,
                exception.StripeError?.Message ?? exception.Message);
            throw new BusinessException(PaymentMessages.ProviderUnavailable);
        }
    }

    // Raised inside this class only, to tell "already refunded" from every other provider failure.
    private sealed class StripeAlreadyRefundedException : Exception
    {
    }

    private static PaymentIntentInfo ToInfo(PaymentIntent intent) => new(
        intent.Id,
        intent.Status switch
        {
            "succeeded" => PaymentIntentState.Succeeded,
            "canceled" => PaymentIntentState.Canceled,
            _ => PaymentIntentState.Open,
        },
        intent.Amount,
        intent.Currency,
        intent.ClientSecret);
}
