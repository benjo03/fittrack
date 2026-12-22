namespace FitTrack.Api.Services.Progress;

public static class ProgressRegistration
{
    public static IServiceCollection AddFitTrackProgress(this IServiceCollection services)
    {
        services.AddScoped<IProgressService, ProgressService>();
        return services;
    }
}
