using FitTrack.Api.Dtos.Chat;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Notifications;

namespace FitTrack.Api.Services.Chat;

// A conversation is the ClientPlan: its client and the trainer of its plan are the only members. Confirmed plans
// can be written to; Completed and Cancelled ones only have a readable history, and only when they have messages.
public interface IChatService
{
    Task<PagedResult<ConversationResponse>> ListConversationsAsync(PagedRequest paging, CancellationToken cancellationToken);

    Task<ConversationResponse> GetConversationAsync(int clientPlanId, CancellationToken cancellationToken);

    // Newest first.
    Task<PagedResult<MessageResponse>> ListMessagesAsync(int clientPlanId, PagedRequest paging, CancellationToken cancellationToken);

    Task<MessageResponse> SendAsync(int clientPlanId, SendMessageRequest request, CancellationToken cancellationToken);

    // Marks the other party's messages as read, and this conversation's NewMessage notifications.
    Task MarkReadAsync(int clientPlanId, CancellationToken cancellationToken);

    // The number of conversations with unread messages.
    Task<UnreadCountResponse> UnreadCountAsync(CancellationToken cancellationToken);

    // Throws when the current user may not join the conversation.
    Task EnsureMemberAsync(int clientPlanId, CancellationToken cancellationToken);
}
