using System.Globalization;

namespace FitTrack.Api.Services.Recommender;

// Runs the ML.NET runtime check once after startup on a worker thread, so a slow or failing check never delays or stops
// the API. BackgroundService tracks the task and awaits it on shutdown.
public sealed class MlRuntimeCheckService(IMlRuntimeCheck check, ILogger<MlRuntimeCheckService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            var result = await Task.Run(check.Run, stoppingToken);
            logger.LogInformation(
                "ML.NET runtime check passed: predicted value {PredictedValue}, reloaded model value {ReloadedValue}, {ContributionCount} feature contributions",
                result.PredictedValue.ToString("F4", CultureInfo.InvariantCulture),
                result.ReloadedValue.ToString("F4", CultureInfo.InvariantCulture),
                result.ContributionCount);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("ML.NET runtime check cancelled because the API is shutting down");
        }
        catch (Exception exception)
        {
            logger.LogError(
                exception,
                "ML.NET runtime check FAILED: the calorie recommender cannot run in this environment, the API keeps running");
        }
    }
}
