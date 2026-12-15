namespace FitTrack.Worker;

public sealed class WorkerHeartbeatService(ILogger<WorkerHeartbeatService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        logger.LogInformation("FitTrack Worker started, heartbeat file {HeartbeatFile}", WorkerConstants.HeartbeatFilePath);

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(WorkerConstants.HeartbeatIntervalSeconds));
        do
        {
            await File.WriteAllTextAsync(
                WorkerConstants.HeartbeatFilePath,
                DateTime.UtcNow.ToString("O"),
                stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
