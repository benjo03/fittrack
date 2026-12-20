namespace FitTrack.Api.Services.Plans;

public static class PlanRegistration
{
    public static IServiceCollection AddFitTrackPlans(this IServiceCollection services)
    {
        services.AddScoped<IVerifiedTrainerGuard, VerifiedTrainerGuard>();
        services.AddScoped<IPlanService, PlanService>();
        services.AddScoped<IPlanCatalogService, PlanCatalogService>();
        services.AddScoped<ITrainerProfileService, TrainerProfileService>();
        return services;
    }
}
