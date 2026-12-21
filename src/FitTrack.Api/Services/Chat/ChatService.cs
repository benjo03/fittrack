using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Chat;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Notifications;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Notifications;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Chat;

// The current user always comes from the token. Message text is never logged.
public sealed class ChatService(
    FitTrackDbContext context,
    ICurrentUserService currentUser,
    INotificationService notifications,
    IChatPusher pusher,
    ILogger<ChatService> logger) : IChatService
{
    private sealed record ConversationRow(
        int ClientPlanId,
        string PlanName,
        int ClientId,
        string ClientName,
        int? TrainerId,
        string? TrainerName,
        ClientPlanStatus Status,
        DateTime Created,
        string? LastContent,
        DateTime? LastSentAt,
        int UnreadCount);

    public async Task<PagedResult<ConversationResponse>> ListConversationsAsync(
        PagedRequest paging,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var ordered = ConversationPlans(userId)
            .OrderByDescending(item => context.Messages
                .Where(message => message.ClientPlanId == item.Id)
                .Max(message => (DateTime?)message.SentAt) ?? item.ApprovedAt ?? item.CreatedAt)
            .ThenByDescending(item => item.Id);
        var page = await ToRows(ordered, userId).ToPagedResultAsync(paging, cancellationToken);

        return new PagedResult<ConversationResponse>
        {
            Items = page.Items.Select(row => ToResponse(row, userId)).ToList(),
            Page = page.Page,
            PageSize = page.PageSize,
            TotalCount = page.TotalCount,
        };
    }

    public async Task<ConversationResponse> GetConversationAsync(int clientPlanId, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        await EnsureMemberAsync(clientPlanId, cancellationToken);
        var row = await ToRows(ConversationPlans(userId).Where(item => item.Id == clientPlanId), userId)
            .SingleAsync(cancellationToken);
        return ToResponse(row, userId);
    }

    public async Task<PagedResult<MessageResponse>> ListMessagesAsync(
        int clientPlanId,
        PagedRequest paging,
        CancellationToken cancellationToken)
    {
        await EnsureMemberAsync(clientPlanId, cancellationToken);
        return await context.Messages
            .AsNoTracking()
            .Where(message => message.ClientPlanId == clientPlanId)
            .OrderByDescending(message => message.SentAt)
            .ThenByDescending(message => message.Id)
            .Select(message => new MessageResponse(
                message.Id,
                message.ClientPlanId,
                message.SenderId == message.ClientPlan.ClientId ? AppRoles.Client : AppRoles.Trainer,
                message.Sender.FirstName + " " + message.Sender.LastName,
                message.Content,
                message.SentAt,
                message.ReadAt))
            .ToPagedResultAsync(paging, cancellationToken);
    }

    public async Task<MessageResponse> SendAsync(
        int clientPlanId,
        SendMessageRequest request,
        CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var content = request.Content.Trim();
        if (content.Length == 0)
        {
            throw new BusinessException(ChatMessages.ContentRequired);
        }

        if (content.Length > FieldLengths.MessageContent)
        {
            throw new BusinessException(ChatMessages.ContentLength);
        }

        var plan = await FindMemberPlanAsync(clientPlanId, userId, cancellationToken);
        if (plan.Status != ClientPlanStatus.Confirmed)
        {
            throw new BusinessException(ChatMessages.SendOnlyConfirmed);
        }

        var sender = await context.Users
            .AsNoTracking()
            .Where(user => user.Id == userId)
            .Select(user => new { user.IsActive, Name = user.FirstName + " " + user.LastName })
            .SingleOrDefaultAsync(cancellationToken);
        if (sender is null || !sender.IsActive)
        {
            throw new ForbiddenException(ChatMessages.SenderInactive);
        }

        var recipientId = userId == plan.ClientId ? plan.TrainerId!.Value : plan.ClientId;
        var message = new Message
        {
            ClientPlanId = clientPlanId,
            SenderId = userId,
            Content = content,
            SentAt = DateTime.UtcNow,
        };
        context.Messages.Add(message);

        // One unread "new message" per conversation is enough; opening the chat reads it.
        var alreadyNotified = await context.Notifications.AnyAsync(
            item => item.UserId == recipientId
                && item.Type == NotificationType.NewMessage
                && item.TargetId == clientPlanId
                && !item.IsRead,
            cancellationToken);
        if (!alreadyNotified)
        {
            notifications.Stage(
                recipientId,
                NotificationType.NewMessage,
                ChatMessages.NewMessageTitle,
                ChatMessages.NewMessageBody(sender.Name),
                clientPlanId);
        }

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            notifications.DiscardStaged();
            throw;
        }

        var response = new MessageResponse(
            message.Id,
            clientPlanId,
            userId == plan.ClientId ? AppRoles.Client : AppRoles.Trainer,
            sender.Name,
            message.Content,
            message.SentAt,
            message.ReadAt);

        await notifications.PushStagedAsync(cancellationToken);
        try
        {
            await pusher.PushAsync(clientPlanId, response, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "Message {MessageId} could not be pushed", message.Id);
        }

        return response;
    }

    public async Task MarkReadAsync(int clientPlanId, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var plan = await FindMemberPlanAsync(clientPlanId, userId, cancellationToken);

        var now = DateTime.UtcNow;
        var messages = await context.Messages
            .Where(message => message.ClientPlanId == clientPlanId && message.SenderId != userId && message.ReadAt == null)
            .ToListAsync(cancellationToken);
        foreach (var message in messages)
        {
            message.ReadAt = now;
        }

        var unreadNotifications = await context.Notifications
            .Where(item => item.UserId == userId
                && item.Type == NotificationType.NewMessage
                && item.TargetId == clientPlanId
                && !item.IsRead)
            .ToListAsync(cancellationToken);
        foreach (var notification in unreadNotifications)
        {
            notification.IsRead = true;
            notification.ReadAt = now;
        }

        await context.SaveChangesAsync(cancellationToken);

        // Only when something was read, and only after it is saved, so the sender's ticks never run ahead of the data.
        if (messages.Count == 0)
        {
            return;
        }

        var readerRole = userId == plan.ClientId ? AppRoles.Client : AppRoles.Trainer;
        var read = new MessagesReadResponse(clientPlanId, readerRole, now, messages.Max(message => message.SentAt));
        try
        {
            await pusher.PushReadAsync(clientPlanId, read, cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "The read state of conversation {ClientPlanId} could not be pushed", clientPlanId);
        }
    }

    public async Task<UnreadCountResponse> UnreadCountAsync(CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        // Conversations with something unread, not messages: a second message in an unread conversation sends no
        // notification, so a message count could not be kept live.
        var count = await context.Messages
            .Where(message => message.SenderId != userId
                && message.ReadAt == null
                && (message.ClientPlan.ClientId == userId || message.ClientPlan.Plan.TrainerId == userId))
            .Select(message => message.ClientPlanId)
            .Distinct()
            .CountAsync(cancellationToken);
        return new UnreadCountResponse(count);
    }

    public async Task EnsureMemberAsync(int clientPlanId, CancellationToken cancellationToken) =>
        await FindMemberPlanAsync(clientPlanId, currentUser.UserId, cancellationToken);

    // Every user-facing read goes through here: the plan must exist, the user must be its client or trainer, and the
    // conversation must be open (Confirmed) or have history (Completed or Cancelled with messages).
    private async Task<PlanMembership> FindMemberPlanAsync(int clientPlanId, int userId, CancellationToken cancellationToken)
    {
        var plan = await context.ClientPlans
            .AsNoTracking()
            .Where(item => item.Id == clientPlanId)
            .Select(item => new PlanMembership(
                item.ClientId,
                item.Plan.TrainerId,
                item.Status,
                context.Messages.Any(message => message.ClientPlanId == item.Id)))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(ChatMessages.NotAvailable);

        if (plan.ClientId != userId && plan.TrainerId != userId)
        {
            throw new ForbiddenException(ChatMessages.NotMember);
        }

        var hasChat = plan.Status == ClientPlanStatus.Confirmed
            || (plan.Status is ClientPlanStatus.Completed or ClientPlanStatus.Cancelled && plan.HasMessages);
        if (!hasChat || plan.TrainerId is null)
        {
            throw new NotFoundException(ChatMessages.NotAvailable);
        }

        return plan;
    }

    // The plans the user has a conversation in. Ordering is applied here, before the projection: SQL Server cannot
    // order by a member of the projected row.
    private IQueryable<ClientPlan> ConversationPlans(int userId) =>
        context.ClientPlans
            .AsNoTracking()
            .Where(item => (item.ClientId == userId || item.Plan.TrainerId == userId)
                && item.Plan.TrainerId != null
                && (item.Status == ClientPlanStatus.Confirmed
                    || ((item.Status == ClientPlanStatus.Completed || item.Status == ClientPlanStatus.Cancelled)
                        && context.Messages.Any(message => message.ClientPlanId == item.Id))));

    private IQueryable<ConversationRow> ToRows(IQueryable<ClientPlan> plans, int userId) =>
        plans.Select(item => new ConversationRow(
                item.Id,
                item.Plan.Name,
                item.ClientId,
                item.Client.FirstName + " " + item.Client.LastName,
                item.Plan.TrainerId,
                item.Plan.Trainer!.FirstName + " " + item.Plan.Trainer.LastName,
                item.Status,
                item.ApprovedAt ?? item.CreatedAt,
                context.Messages
                    .Where(message => message.ClientPlanId == item.Id)
                    .OrderByDescending(message => message.SentAt)
                    .ThenByDescending(message => message.Id)
                    .Select(message => message.Content)
                    .FirstOrDefault(),
                context.Messages
                    .Where(message => message.ClientPlanId == item.Id)
                    .Max(message => (DateTime?)message.SentAt),
                context.Messages.Count(message => message.ClientPlanId == item.Id
                    && message.SenderId != userId
                    && message.ReadAt == null)));

    private static ConversationResponse ToResponse(ConversationRow row, int userId) => new(
        row.ClientPlanId,
        row.PlanName,
        userId == row.ClientId ? row.TrainerName ?? string.Empty : row.ClientName,
        row.Status,
        row.Status == ClientPlanStatus.Confirmed,
        Preview(row.LastContent),
        row.LastSentAt,
        row.UnreadCount);

    private static string? Preview(string? content) =>
        content is null || content.Length <= ChatConstants.PreviewLength
            ? content
            : content[..ChatConstants.PreviewLength];

    private sealed record PlanMembership(int ClientId, int? TrainerId, ClientPlanStatus Status, bool HasMessages);
}
