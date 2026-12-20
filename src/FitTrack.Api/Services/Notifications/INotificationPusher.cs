using FitTrack.Api.Dtos.Notifications;

namespace FitTrack.Api.Services.Notifications;

// Sends a saved notification to every open connection of its user.
public interface INotificationPusher
{
    Task PushAsync(int userId, NotificationResponse notification, CancellationToken cancellationToken);
}
