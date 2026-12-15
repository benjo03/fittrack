using Microsoft.Extensions.Configuration;

namespace FitTrack.Api.Options;

// PayPal is optional (step P.1), so none of these values is required to start the API.
public sealed class PayPalOptions
{
    [ConfigurationKeyName("PAYPAL_CLIENT_ID")]
    public string? ClientId { get; set; }

    [ConfigurationKeyName("PAYPAL_CLIENT_SECRET")]
    public string? ClientSecret { get; set; }

    [ConfigurationKeyName("PAYPAL_BASE_URL")]
    public string? BaseUrl { get; set; }
}
