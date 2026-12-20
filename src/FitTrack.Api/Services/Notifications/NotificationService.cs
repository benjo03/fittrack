using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Notifications;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.CurrentUser;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Notifications;

public sealed class NotificationService(
    FitTrackDbContext context,
    ICurrentUserService currentUser,
    INotificationPusher pusher,
    ILogger<NotificationService> logger) : INotificationService
{
    private readonly List<Notification> _staged = [];

    public void Stage(int userId, NotificationType type, string title, string body, int? targetId = null)
    {
        var notification = new Notification
        {
            UserId = userId,
            Type = type,
            Title = title,
            Body = body,
            IsRead = false,
            CreatedAt = DateTime.UtcNow,
            TargetId = targetId,
        };
        context.Notifications.Add(notification);
        _staged.Add(notification);
    }

    public async Task PushStagedAsync(CancellationToken cancellationToken)
    {
        var saved = _staged.Where(item => context.Entry(item).State == EntityState.Unchanged).ToList();
        _staged.Clear();

        foreach (var notification in saved)
        {
            try
            {
                await pusher.PushAsync(notification.UserId, ToResponse(notification), cancellationToken);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogError(exception, "Notification {NotificationId} could not be pushed", notification.Id);
            }
        }
    }

    public void DiscardStaged()
    {
        foreach (var notification in _staged)
        {
            context.Entry(notification).State = EntityState.Detached;
        }

        _staged.Clear();
    }

    public async Task<PagedResult<NotificationResponse>> ListAsync(
        PagedRequest paging,
        NotificationFilter filter,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var query = context.Notifications.AsNoTracking().Where(item => item.UserId == userId);
        if (filter.UnreadOnly)
        {
            query = query.Where(item => !item.IsRead);
        }

        return await query
            .OrderByDescending(item => item.CreatedAt)
            .ThenByDescending(item => item.Id)
            .Select(item => new NotificationResponse(
                item.Id,
                item.Type,
                item.Title,
                item.Body,
                item.IsRead,
                item.CreatedAt,
                item.ReadAt,
                item.TargetId))
            .ToPagedResultAsync(paging, cancellationToken);
    }

    public async Task<UnreadCountResponse> UnreadCountAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var count = await context.Notifications.CountAsync(item => item.UserId == userId && !item.IsRead, cancellationToken);
        return new UnreadCountResponse(count);
    }

    public async Task MarkReadAsync(int id, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var notification = await context.Notifications
            .SingleOrDefaultAsync(item => item.Id == id && item.UserId == userId, cancellationToken)
            ?? throw new NotFoundException(NotificationMessages.NotFound);

        if (notification.IsRead)
        {
            return;
        }

        notification.IsRead = true;
        notification.ReadAt = DateTime.UtcNow;
        await context.SaveChangesAsync(cancellationToken);
    }

    public async Task MarkAllReadAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var unread = await context.Notifications
            .Where(item => item.UserId == userId && !item.IsRead)
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        foreach (var notification in unread)
        {
            notification.IsRead = true;
            notification.ReadAt = now;
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static NotificationResponse ToResponse(Notification item) => new(
        item.Id,
        item.Type,
        item.Title,
        item.Body,
        item.IsRead,
        item.CreatedAt,
        item.ReadAt,
        item.TargetId);
}
