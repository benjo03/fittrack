using FitTrack.Api.Filters;

namespace FitTrack.Api.Services.Recommender;

public static class RecommenderRegistration
{
    public static IServiceCollection AddFitTrackRecommender(this IServiceCollection services)
    {
        services.AddSingleton<IMaintenanceModel, MaintenanceModel>();
        services.AddHostedService<MaintenanceModelStartupService>();
        services.AddScoped<IRecommendationService, RecommendationService>();
        services.AddScoped<RefreshRecommendationFilter>();
        return services;
    }
}
