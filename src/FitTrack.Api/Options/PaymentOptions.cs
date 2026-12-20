using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;
using Microsoft.Extensions.Configuration;

namespace FitTrack.Api.Options;

// Only Stripe test keys are accepted. The webhook secret is optional: without it the webhook endpoint
// refuses every request and the verify endpoint still confirms payments.
public sealed class PaymentOptions
{
    [ConfigurationKeyName("PAYMENT_CURRENCY")]
    [Required]
    [RegularExpression(PaymentConstants.CurrencyPattern)]
    public string Currency { get; set; } = string.Empty;

    [ConfigurationKeyName("STRIPE_SECRET_KEY")]
    [Required]
    [RegularExpression(PaymentConstants.SecretKeyPattern)]
    public string StripeSecretKey { get; set; } = string.Empty;

    [ConfigurationKeyName("STRIPE_PUBLISHABLE_KEY")]
    [Required]
    [RegularExpression(PaymentConstants.PublishableKeyPattern)]
    public string StripePublishableKey { get; set; } = string.Empty;

    [ConfigurationKeyName("STRIPE_WEBHOOK_SECRET")]
    public string? StripeWebhookSecret { get; set; }
}
