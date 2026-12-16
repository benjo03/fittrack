using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace FitTrack.Api.Options;

public sealed class CorsOptions : IValidatableObject
{
    // Comma separated list of explicit origins, for example "http://localhost:5000,http://10.0.2.2:5000".
    [ConfigurationKeyName("CORS_ALLOWED_ORIGINS")]
    [Required]
    public string AllowedOrigins { get; set; } = string.Empty;

    public IReadOnlyList<string> GetOrigins() =>
        AllowedOrigins.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var origins = GetOrigins();
        if (origins.Count == 0)
        {
            yield return new ValidationResult("CORS_ALLOWED_ORIGINS must contain at least one origin.", [nameof(AllowedOrigins)]);
        }

        foreach (var origin in origins)
        {
            if (!IsExplicitOrigin(origin))
            {
                yield return new ValidationResult(
                    $"CORS_ALLOWED_ORIGINS entry '{origin}' is not an explicit origin. Use scheme://host[:port] " +
                    "(for example http://localhost:5000) with no path, no trailing slash and no wildcard.",
                    [nameof(AllowedOrigins)]);
            }
        }
    }

    private static bool IsExplicitOrigin(string origin) =>
        Uri.TryCreate(origin, UriKind.Absolute, out var uri)
        && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
        && string.Equals(origin, uri.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase);
}
