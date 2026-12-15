using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Configuration;

namespace FitTrack.Worker.Options;

public sealed class WorkerRetryOptions
{
    [ConfigurationKeyName("WORKER_MAX_RETRY_ATTEMPTS")]
    [Range(1, int.MaxValue)]
    public int MaxRetryAttempts { get; set; }

    [ConfigurationKeyName("WORKER_INITIAL_RETRY_DELAY_SECONDS")]
    [Range(1, int.MaxValue)]
    public int InitialRetryDelaySeconds { get; set; }
}
