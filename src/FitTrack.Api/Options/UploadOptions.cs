using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace FitTrack.Api.Options;

public sealed class UploadOptions
{
    [ConfigurationKeyName("UPLOADS_PATH")]
    [Required]
    public string Path { get; set; } = string.Empty;

    [ConfigurationKeyName("UPLOAD_MAX_SIZE_BYTES")]
    [Range(1, int.MaxValue)]
    public int MaxSizeBytes { get; set; }
}
