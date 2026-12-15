using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace FitTrack.Api.Options;

public sealed class DatabaseOptions
{
    [ConfigurationKeyName("DB_CONNECTION_STRING")]
    [Required]
    public string ConnectionString { get; set; } = string.Empty;
}
