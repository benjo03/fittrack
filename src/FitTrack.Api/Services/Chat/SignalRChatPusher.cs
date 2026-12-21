using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Chat;
using FitTrack.Api.Hubs;
using Microsoft.AspNetCore.SignalR;

namespace FitTrack.Api.Services.Chat;

public sealed class SignalRChatPusher(IHubContext<ChatHub> hub) : IChatPusher
{
    public Task PushAsync(int clientPlanId, MessageResponse message, CancellationToken cancellationToken) =>
        hub.Clients.Group(ChatConstants.GroupFor(clientPlanId))
            .SendAsync(ChatConstants.ReceivedMethod, message, cancellationToken);

    public Task PushReadAsync(int clientPlanId, MessagesReadResponse read, CancellationToken cancellationToken) =>
        hub.Clients.Group(ChatConstants.GroupFor(clientPlanId))
            .SendAsync(ChatConstants.ReadMethod, read, cancellationToken);
}
