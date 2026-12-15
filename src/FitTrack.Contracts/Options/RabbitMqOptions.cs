using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace FitTrack.Contracts.Options;

// Lives in Contracts because both the Api (publisher) and the Worker (consumer) read the same
// RABBITMQ_* settings; keeping one class avoids two copies that could drift apart.
public sealed class RabbitMqOptions
{
    [ConfigurationKeyName("RABBITMQ_HOST")]
    [Required]
    public string Host { get; set; } = string.Empty;

    [ConfigurationKeyName("RABBITMQ_PORT")]
    [Range(1, 65535)]
    public int Port { get; set; }

    [ConfigurationKeyName("RABBITMQ_USERNAME")]
    [Required]
    public string Username { get; set; } = string.Empty;

    [ConfigurationKeyName("RABBITMQ_PASSWORD")]
    [Required]
    public string Password { get; set; } = string.Empty;

    [ConfigurationKeyName("RABBITMQ_VIRTUAL_HOST")]
    [Required]
    public string VirtualHost { get; set; } = string.Empty;

    [ConfigurationKeyName("RABBITMQ_EMAIL_QUEUE")]
    [Required]
    public string EmailQueue { get; set; } = string.Empty;

    [ConfigurationKeyName("RABBITMQ_SENDER")]
    [Required]
    public string Sender { get; set; } = string.Empty;
}
