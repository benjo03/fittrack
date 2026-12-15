using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace FitTrack.Worker.Options;

public sealed class SmtpOptions
{
    [ConfigurationKeyName("SMTP_HOST")]
    [Required]
    public string Host { get; set; } = string.Empty;

    [ConfigurationKeyName("SMTP_PORT")]
    [Range(1, 65535)]
    public int Port { get; set; }

    [ConfigurationKeyName("SMTP_USE_SSL")]
    public bool UseSsl { get; set; }

    [ConfigurationKeyName("SMTP_USERNAME")]
    [Required]
    public string Username { get; set; } = string.Empty;

    [ConfigurationKeyName("SMTP_PASSWORD")]
    [Required]
    public string Password { get; set; } = string.Empty;

    [ConfigurationKeyName("SMTP_FROM_ADDRESS")]
    [Required]
    public string FromAddress { get; set; } = string.Empty;

    [ConfigurationKeyName("SMTP_FROM_NAME")]
    [Required]
    public string FromName { get; set; } = string.Empty;
}
