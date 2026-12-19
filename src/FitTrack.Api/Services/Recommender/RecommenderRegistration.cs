namespace FitTrack.Api.Services.Recommender;

public static class RecommenderRegistration
{
    public static IServiceCollection AddFitTrackRecommender(this IServiceCollection services)
    {
        services.AddSingleton<IMlRuntimeCheck, MlRuntimeCheck>();
        services.AddHostedService<MlRuntimeCheckService>();
        return services;
    }
}
