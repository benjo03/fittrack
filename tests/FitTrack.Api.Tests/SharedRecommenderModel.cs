using FitTrack.Api.Options;
using FitTrack.Api.Services.Recommender;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace FitTrack.Api.Tests;

// The API has one model per process. The test hosts share one too: hundreds of them training at the same moment
// would exhaust the thread pool and the memory.
internal static class SharedRecommenderModel
{
    private static readonly MaintenanceModel Model = new(
        Microsoft.Extensions.Options.Options.Create(new RecommenderOptions
        {
            ModelDirectory = TestConfiguration.Valid()["RECOMMENDER_MODEL_DIR"]!,
            TrainingDataPath = TestConfiguration.Valid()["RECOMMENDER_TRAINING_DATA_PATH"]!,
            Phase2MinDays = 14,
            WindowDays = 30,
        }),
        NullLogger<MaintenanceModel>.Instance);

    // Replaces the model and leaves out its preparation at startup.
    public static void Use(IServiceCollection services)
    {
        var startup = services.Single(service => service.ImplementationType == typeof(MaintenanceModelStartupService));
        services.Remove(startup);
        services.AddSingleton<IMaintenanceModel>(Model);
    }
}
