using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace FitTrack.Api.Options;

public sealed class CorsOptions
{
    // Comma separated list of explicit origins.
    [ConfigurationKeyName("CORS_ALLOWED_ORIGINS")]
    [Required]
    public string AllowedOrigins { get; set; } = string.Empty;
}
