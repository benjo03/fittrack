using FitTrack.Contracts.Options;

namespace FitTrack.Api.Options;

public static class OptionsRegistration
{
    // Every options class binds the flat .env keys from the root configuration and is validated at startup.
    public static IServiceCollection AddFitTrackOptions(this IServiceCollection services, IConfiguration configuration)
    {
        AddValidated<DatabaseOptions>(services, configuration);
        AddValidated<JwtOptions>(services, configuration);
        AddValidated<RabbitMqOptions>(services, configuration);
        AddValidated<PaymentOptions>(services, configuration);
        AddValidated<PayPalOptions>(services, configuration);
        AddValidated<CorsOptions>(services, configuration);
        AddValidated<UploadOptions>(services, configuration);
        AddValidated<BusinessRulesOptions>(services, configuration);
        AddValidated<RecommenderOptions>(services, configuration);
        return services;
    }

    private static void AddValidated<TOptions>(IServiceCollection services, IConfiguration configuration)
        where TOptions : class
    {
        services.AddOptions<TOptions>()
            .Bind(configuration)
            .ValidateDataAnnotations()
            .ValidateOnStart();
    }
}
