using FitTrack.Api.Dtos.Chat;

namespace FitTrack.Api.Services.Chat;

// Sends to everyone who joined the conversation, only for what was saved.
public interface IChatPusher
{
    Task PushAsync(int clientPlanId, MessageResponse message, CancellationToken cancellationToken);

    Task PushReadAsync(int clientPlanId, MessagesReadResponse read, CancellationToken cancellationToken);
}
