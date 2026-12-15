using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace FitTrack.Api.Options;

public sealed class JwtOptions
{
    public const int MinKeyLength = 64;

    [ConfigurationKeyName("JWT_KEY")]
    [Required]
    [MinLength(MinKeyLength)]
    public string Key { get; set; } = string.Empty;

    [ConfigurationKeyName("JWT_ISSUER")]
    [Required]
    public string Issuer { get; set; } = string.Empty;

    [ConfigurationKeyName("JWT_AUDIENCE")]
    [Required]
    public string Audience { get; set; } = string.Empty;

    [ConfigurationKeyName("JWT_EXPIRY_MINUTES")]
    [Range(1, int.MaxValue)]
    public int ExpiryMinutes { get; set; }
}
