using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Notifications;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Services.Notifications;

// Writers use Stage, then save with their own SaveChanges or transaction, and call PushStagedAsync only after the
// commit. Stage never saves, so a notification is stored exactly when the change it describes is stored.
public interface INotificationService
{
    void Stage(int userId, NotificationType type, string title, string body, int? targetId = null);

    // Sends what was saved. A staged row that was not saved (rolled back, discarded) is skipped.
    // A failed push is only logged: the notification is stored and shows in the list.
    Task PushStagedAsync(CancellationToken cancellationToken);

    // Forgets the staged rows and detaches them, for a save that failed.
    void DiscardStaged();

    Task<PagedResult<NotificationResponse>> ListAsync(PagedRequest paging, NotificationFilter filter, CancellationToken cancellationToken);

    Task<UnreadCountResponse> UnreadCountAsync(CancellationToken cancellationToken);

    Task MarkReadAsync(int id, CancellationToken cancellationToken);

    Task MarkAllReadAsync(CancellationToken cancellationToken);
}
