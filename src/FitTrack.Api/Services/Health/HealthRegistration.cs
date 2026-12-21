namespace FitTrack.Api.Services.Health;

public static class HealthRegistration
{
    public static IServiceCollection AddFitTrackHealth(this IServiceCollection services)
    {
        services.AddScoped<IHealthLogService, HealthLogService>();
        services.AddScoped<IGoalService, GoalService>();
        return services;
    }
}
