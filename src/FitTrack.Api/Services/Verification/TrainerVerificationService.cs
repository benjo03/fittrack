using System.Linq.Expressions;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Verification;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Messaging;
using FitTrack.Api.Services.Notifications;
using FitTrack.Contracts.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Verification;

// The only code that changes a TrainerVerification status. It stores who decided, when and why.
public sealed class TrainerVerificationService(
    FitTrackDbContext context,
    ICurrentUserService currentUser,
    IEmailPublisher emailPublisher,
    INotificationService notifications,
    ILogger<TrainerVerificationService> logger) : ITrainerVerificationService
{
    private static readonly Expression<Func<TrainerVerification, TrainerVerificationResponse>> ToResponse = verification =>
        new TrainerVerificationResponse(
            verification.Id,
            verification.Trainer.FirstName + " " + verification.Trainer.LastName,
            verification.Trainer.Username,
            verification.Trainer.Email,
            verification.Trainer.Bio,
            verification.Status,
            verification.SubmittedAt,
            verification.ReviewedBy == null
                ? null
                : verification.ReviewedBy.FirstName + " " + verification.ReviewedBy.LastName,
            verification.ReviewedAt,
            verification.RejectionReason);

    public async Task<PagedResult<TrainerVerificationResponse>> ListAsync(
        PagedRequest paging,
        TrainerVerificationFilter filter,
        CancellationToken cancellationToken)
    {
        var query = context.TrainerVerifications.AsNoTracking();

        if (filter.Status is { } status)
        {
            query = query.Where(verification => verification.Status == status);
        }

        var term = filter.Search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            query = query.Where(verification =>
                verification.Trainer.Username.Contains(term)
                || verification.Trainer.FirstName.Contains(term)
                || verification.Trainer.LastName.Contains(term)
                || verification.Trainer.Email.Contains(term));
        }

        // A decided request moves to the top of its tab, a new one to the top of the pending tab.
        return await query
            .OrderByDescending(verification => verification.ReviewedAt ?? verification.SubmittedAt)
            .ThenByDescending(verification => verification.Id)
            .Select(ToResponse)
            .ToPagedResultAsync(paging, cancellationToken);
    }

    public async Task<TrainerVerificationResponse> GetAsync(int id, CancellationToken cancellationToken) =>
        await context.TrainerVerifications
            .AsNoTracking()
            .Where(verification => verification.Id == id)
            .Select(ToResponse)
            .SingleOrDefaultAsync(cancellationToken)
        ?? throw new NotFoundException(AdminMessages.VerificationNotFound);

    public Task<TrainerVerificationResponse> VerifyAsync(int id, CancellationToken cancellationToken) =>
        DecideAsync(id, TrainerVerificationStatus.Verified, reason: null, cancellationToken);

    public Task<TrainerVerificationResponse> RejectAsync(int id, RejectTrainerRequest request, CancellationToken cancellationToken) =>
        DecideAsync(id, TrainerVerificationStatus.Rejected, request.Reason, cancellationToken);

    private async Task<TrainerVerificationResponse> DecideAsync(
        int id,
        TrainerVerificationStatus target,
        string? reason,
        CancellationToken cancellationToken)
    {
        var verification = await context.TrainerVerifications
            .Include(x => x.Trainer)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException(AdminMessages.VerificationNotFound);

        TrainerVerificationTransitions.EnsureAllowed(verification.Status, target);

        var trimmedReason = reason?.Trim();
        if (target == TrainerVerificationStatus.Rejected && string.IsNullOrEmpty(trimmedReason))
        {
            throw new BusinessException(
                ValidationMessages.ReasonRequired,
                new Dictionary<string, string[]> { ["reason"] = [ValidationMessages.ReasonRequired] });
        }

        var reviewerId = currentUser.UserId;
        var now = DateTime.UtcNow;
        verification.Status = target;
        verification.ReviewedById = reviewerId;
        verification.ReviewedAt = now;
        verification.RejectionReason = target == TrainerVerificationStatus.Rejected ? trimmedReason : null;

        var rejected = target == TrainerVerificationStatus.Rejected;
        notifications.Stage(
            verification.TrainerId,
            NotificationType.TrainerVerificationResult,
            rejected ? NotificationMessages.VerificationRejectedTitle : NotificationMessages.VerificationApprovedTitle,
            rejected ? NotificationMessages.VerificationRejectedBody(trimmedReason!) : NotificationMessages.VerificationApprovedBody);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another admin decided between the read and the save.
            notifications.DiscardStaged();
            throw new ConflictException(AdminMessages.VerificationAlreadyDecided);
        }

        logger.LogInformation(
            "Trainer verification {VerificationId} of user {TrainerId} set to {Status} by user {ReviewerId}",
            verification.Id,
            verification.TrainerId,
            target,
            reviewerId);

        await notifications.PushStagedAsync(cancellationToken);
        await SendEmailAsync(verification, trimmedReason, now, cancellationToken);
        return await GetResponseAsync(verification, cancellationToken);
    }

    private async Task<TrainerVerificationResponse> GetResponseAsync(
        TrainerVerification verification,
        CancellationToken cancellationToken)
    {
        var reviewerName = await context.Users
            .Where(user => user.Id == verification.ReviewedById)
            .Select(user => user.FirstName + " " + user.LastName)
            .SingleOrDefaultAsync(cancellationToken);

        var trainer = verification.Trainer;
        return new TrainerVerificationResponse(
            verification.Id,
            trainer.FirstName + " " + trainer.LastName,
            trainer.Username,
            trainer.Email,
            trainer.Bio,
            verification.Status,
            verification.SubmittedAt,
            reviewerName,
            verification.ReviewedAt,
            verification.RejectionReason);
    }

    private async Task SendEmailAsync(
        TrainerVerification verification,
        string? reason,
        DateTime reviewedAt,
        CancellationToken cancellationToken)
    {
        var trainer = verification.Trainer;
        var message = verification.Status == TrainerVerificationStatus.Verified
            ? new EmailMessage(
                trainer.Email,
                EmailTexts.TrainerVerifiedSubject,
                EmailTexts.TrainerVerifiedBody(trainer.FirstName, reviewedAt))
            : new EmailMessage(
                trainer.Email,
                EmailTexts.TrainerRejectedSubject,
                EmailTexts.TrainerRejectedBody(trainer.FirstName, reason!, reviewedAt));

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(AuthConstants.EmailPublishTimeoutSeconds));
        try
        {
            await emailPublisher.PublishAsync(message, timeout.Token);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The decision is already saved and must stay, so a missing e-mail is only logged.
            logger.LogError(exception, "Verification e-mail for trainer {TrainerId} could not be published", trainer.Id);
        }
    }
}
