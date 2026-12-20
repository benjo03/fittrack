using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Dtos.Notifications;

// The id is only for "mark as read"; screens never show it.
public sealed record NotificationResponse(
    int Id,
    NotificationType Type,
    string Title,
    string Body,
    bool IsRead,
    DateTime CreatedAt,
    DateTime? ReadAt);

public sealed record UnreadCountResponse(int Count);
