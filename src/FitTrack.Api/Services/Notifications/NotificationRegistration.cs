namespace FitTrack.Api.Services.Notifications;

public static class NotificationRegistration
{
    public static IServiceCollection AddFitTrackNotifications(this IServiceCollection services)
    {
        services.AddScoped<INotificationService, NotificationService>();
        services.AddSingleton<INotificationPusher, SignalRNotificationPusher>();
        return services;
    }
}
