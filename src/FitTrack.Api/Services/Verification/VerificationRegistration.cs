namespace FitTrack.Api.Services.Verification;

public static class VerificationRegistration
{
    public static IServiceCollection AddFitTrackVerification(this IServiceCollection services)
    {
        services.AddScoped<ITrainerVerificationService, TrainerVerificationService>();
        return services;
    }
}
