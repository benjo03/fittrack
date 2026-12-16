namespace FitTrack.Api.Services.Messaging;

public static class MessagingRegistration
{
    public static IServiceCollection AddFitTrackMessaging(this IServiceCollection services)
    {
        services.AddSingleton<IEmailPublisher, RabbitMqEmailPublisher>();
        return services;
    }
}
