using FitTrack.Api.Services.PersonalPlans;

namespace FitTrack.Api.Services.Plans;

public static class PlanRegistration
{
    public static IServiceCollection AddFitTrackPlans(this IServiceCollection services)
    {
        services.AddScoped<PlanContentSynchronizer>();
        services.AddScoped<IVerifiedTrainerGuard, VerifiedTrainerGuard>();
        services.AddScoped<IPlanService, PlanService>();
        services.AddScoped<IPersonalPlanService, PersonalPlanService>();
        services.AddScoped<IPlanCatalogService, PlanCatalogService>();
        services.AddScoped<ITrainerProfileService, TrainerProfileService>();
        return services;
    }
}
