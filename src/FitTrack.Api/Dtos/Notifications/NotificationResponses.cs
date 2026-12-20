using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Dtos.Notifications;

// The ids are for "mark as read" and for opening the target; screens never show them.
public sealed record NotificationResponse(
    int Id,
    NotificationType Type,
    string Title,
    string Body,
    bool IsRead,
    DateTime CreatedAt,
    DateTime? ReadAt,
    int? TargetId);

public sealed record UnreadCountResponse(int Count);
