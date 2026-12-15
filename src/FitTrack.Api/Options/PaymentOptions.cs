using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace FitTrack.Api.Options;

public sealed class PaymentOptions
{
    [ConfigurationKeyName("PAYMENT_CURRENCY")]
    [Required]
    public string Currency { get; set; } = string.Empty;

    [ConfigurationKeyName("STRIPE_SECRET_KEY")]
    [Required]
    public string StripeSecretKey { get; set; } = string.Empty;

    [ConfigurationKeyName("STRIPE_PUBLISHABLE_KEY")]
    [Required]
    public string StripePublishableKey { get; set; } = string.Empty;

    [ConfigurationKeyName("STRIPE_WEBHOOK_SECRET")]
    [Required]
    public string StripeWebhookSecret { get; set; } = string.Empty;
}
