namespace FitTrack.Api.Services.Recommender;

// Prepares the model after startup on a worker thread, so training neither delays nor stops the API. If it fails,
// recommendations fall back to the formula.
public sealed class MaintenanceModelStartupService(IMaintenanceModel model, ILogger<MaintenanceModelStartupService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Run(model.EnsureReady, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            logger.LogInformation("Preparing the recommender model was cancelled because the API is shutting down");
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "The recommender model could not be prepared, recommendations use the formula");
        }
    }
}
