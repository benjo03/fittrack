namespace FitTrack.Api.Services.Dashboard;

public static class DashboardRegistration
{
    public static IServiceCollection AddFitTrackDashboard(this IServiceCollection services)
    {
        services.AddScoped<IDashboardService, DashboardService>();
        return services;
    }
}
