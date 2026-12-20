using FitTrack.Api.Services.ClientPlans;

namespace FitTrack.Api.Services.Payments;

public static class PaymentRegistration
{
    public static IServiceCollection AddFitTrackPayments(this IServiceCollection services)
    {
        services.AddHttpClient();
        services.AddScoped<IPaymentService, StripePaymentService>();
        services.AddScoped<IClientPlanStateMachine, ClientPlanStateMachine>();
        services.AddScoped<IClientPlanPaymentService, ClientPlanPaymentService>();
        services.AddScoped<IClientPlanService, ClientPlanService>();
        return services;
    }
}
