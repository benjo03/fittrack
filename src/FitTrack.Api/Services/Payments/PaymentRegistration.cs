namespace FitTrack.Api.Services.Payments;

public static class PaymentRegistration
{
    public static IServiceCollection AddFitTrackPayments(this IServiceCollection services)
    {
        services.AddHttpClient();
        services.AddScoped<IPaymentService, StripePaymentService>();
        services.AddScoped<IClientPlanStateMachine, ClientPlanStateMachine>();
        services.AddScoped<IClientPlanPaymentService, ClientPlanPaymentService>();
        return services;
    }
}
