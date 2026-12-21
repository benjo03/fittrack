namespace FitTrack.Api.Services.News;

public static class NewsRegistration
{
    // The image storage is registered once with the exercises.
    public static IServiceCollection AddFitTrackNews(this IServiceCollection services)
    {
        services.AddScoped<INewsService, NewsService>();
        return services;
    }
}
