using FitTrack.Api.Services.ClientPlans;

namespace FitTrack.Api.Services.TrainerClients;

public static class TrainerClientRegistration
{
    public static IServiceCollection AddFitTrackTrainerClients(this IServiceCollection services)
    {
        services.AddScoped<ITrainerClientService, TrainerClientService>();
        services.AddScoped<IClientPlanContentService, ClientPlanContentService>();
        return services;
    }
}
