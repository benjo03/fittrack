namespace FitTrack.Api.Services.Reports;

public static class ReportRegistration
{
    public static IServiceCollection AddFitTrackReports(this IServiceCollection services)
    {
        services.AddScoped<IReportService, ReportService>();
        return services;
    }
}
