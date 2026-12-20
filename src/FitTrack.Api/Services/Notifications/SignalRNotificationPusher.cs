using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Notifications;
using FitTrack.Api.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace FitTrack.Api.Services.Notifications;

public sealed class SignalRNotificationPusher(IHubContext<NotificationHub> hub) : INotificationPusher
{
    public Task PushAsync(int userId, NotificationResponse notification, CancellationToken cancellationToken) =>
        hub.Clients.Group(NotificationConstants.GroupFor(userId))
            .SendAsync(NotificationConstants.ReceivedMethod, notification, cancellationToken);
}
