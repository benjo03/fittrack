using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Dtos.Chat;

// SenderRole (Client or Trainer) tells a screen which messages are the user's own. The text is plain text.
public sealed record MessageResponse(
    int Id,
    int ClientPlanId,
    string SenderRole,
    string SenderName,
    string Content,
    DateTime SentAt,
    DateTime? ReadAt);

// LastMessage is only the start of the last text. CanSend is false when the plan is no longer Confirmed.
public sealed record ConversationResponse(
    int ClientPlanId,
    string PlanName,
    string OtherPartyName,
    ClientPlanStatus Status,
    bool CanSend,
    string? LastMessage,
    DateTime? LastMessageAt,
    int UnreadCount);

// Pushed to the conversation after one side read it. Every message of the other side sent up to UpTo (the newest one
// that was marked) is read at ReadAt.
// It carries no message text.
public sealed record MessagesReadResponse(int ClientPlanId, string ReaderRole, DateTime ReadAt, DateTime UpTo);
