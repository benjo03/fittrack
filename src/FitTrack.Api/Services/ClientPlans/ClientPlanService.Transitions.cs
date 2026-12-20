using System.Globalization;
using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.ClientPlans;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.Notifications;
using FitTrack.Api.Services.Payments;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.ClientPlans;

public sealed partial class ClientPlanService
{
    public async Task<ClientPlanDetailsResponse> AcceptAsync(int id, CancellationToken cancellationToken)
    {
        var (clientPlan, payment) = await LoadAsync(id, cancellationToken);
        stateMachine.Apply(clientPlan, ClientPlanStatus.Confirmed, Actor, reason: null);
        EnsurePaid(payment);

        // The copy is made from the stored plan, also when it was unpublished or deleted after the purchase.
        clientPlan.PersonalPlan = await CopyPlanAsync(clientPlan.PlanId, cancellationToken);
        notifications.Stage(
            clientPlan.ClientId,
            NotificationType.PlanConfirmed,
            NotificationMessages.PlanConfirmedTitle,
            NotificationMessages.PlanConfirmedBody(clientPlan.Plan.Name, clientPlan.StartDate!.Value, clientPlan.EndDate!.Value),
            clientPlan.Id);
        await SaveClaimAsync(cancellationToken);
        await notifications.PushStagedAsync(cancellationToken);

        logger.LogInformation("Trainer {TrainerId} accepted purchase {ClientPlanId}", currentUser.UserId, id);
        await SendAcceptedEmailAsync(id, cancellationToken);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<ClientPlanDetailsResponse> RejectAsync(int id, ClientPlanReasonRequest request, CancellationToken cancellationToken)
    {
        var (clientPlan, payment) = await LoadAsync(id, cancellationToken);
        if (clientPlan.Status != ClientPlanStatus.Pending)
        {
            throw new BusinessException(ClientPlanMessages.RejectOnlyPending);
        }

        EnsurePaid(payment);
        return await CancelCoreAsync(clientPlan, payment, request.Reason, rejected: true, cancellationToken);
    }

    public async Task<ClientPlanDetailsResponse> CancelAsync(int id, ClientPlanReasonRequest request, CancellationToken cancellationToken)
    {
        var (clientPlan, payment) = await LoadAsync(id, cancellationToken);
        return await CancelCoreAsync(clientPlan, payment, request.Reason, rejected: false, cancellationToken);
    }

    public async Task<ClientPlanDetailsResponse> CompleteAsync(int id, CancellationToken cancellationToken)
    {
        var (clientPlan, _) = await LoadAsync(id, cancellationToken);
        stateMachine.Apply(clientPlan, ClientPlanStatus.Completed, Actor, reason: null);

        // The plan is over after its last day, by the date of the server in UTC.
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (clientPlan.EndDate is not { } endDate || today <= endDate)
        {
            throw new BusinessException(ClientPlanMessages.CompleteTooEarly(clientPlan.EndDate ?? today));
        }

        await SaveClaimAsync(cancellationToken);
        logger.LogInformation("Purchase {ClientPlanId} completed by user {UserId}", id, currentUser.UserId);
        return await GetAsync(id, cancellationToken);
    }

    private async Task<ClientPlanDetailsResponse> CancelCoreAsync(
        ClientPlan clientPlan,
        Payment? payment,
        string reason,
        bool rejected,
        CancellationToken cancellationToken)
    {
        var actor = Actor;
        var statusBefore = clientPlan.Status;
        var wasPaid = payment?.Status == PaymentStatus.Completed;
        string? refundText = null;

        if (wasPaid)
        {
            refundText = await CancelPaidAsync(clientPlan, payment!, statusBefore, actor, reason, rejected, cancellationToken);
        }
        else
        {
            await CancelUnpaidAsync(clientPlan, payment, actor, reason, rejected, cancellationToken);
        }

        logger.LogInformation(
            "Purchase {ClientPlanId} {Action} by user {UserId}, refunded: {Refunded}",
            clientPlan.Id,
            rejected ? "rejected" : "cancelled",
            actor.UserId,
            wasPaid);
        await notifications.PushStagedAsync(cancellationToken);
        await SendCancelledEmailsAsync(clientPlan.Id, actor, reason.Trim(), rejected, refundText, cancellationToken);
        return await GetAsync(clientPlan.Id, cancellationToken);
    }

    // The claim comes first, so the loser of a race never touches the money. When the refund fails, the
    // transaction is rolled back and the purchase stays as it was. When the refund worked and the final save
    // fails, a repeated cancel finds the same refund at the provider (same key) and records it.
    private async Task<string> CancelPaidAsync(
        ClientPlan clientPlan,
        Payment payment,
        ClientPlanStatus statusBefore,
        ClientPlanActor actor,
        string reason,
        bool rejected,
        CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            stateMachine.Apply(clientPlan, ClientPlanStatus.Cancelled, actor, reason);
            await SaveClaimAsync(cancellationToken);

            var now = DateTime.UtcNow;
            var amount = RefundCalculator.Calculate(payment, statusBefore, now);
            var refund = await payments.RefundAsync(
                payment.ExternalPaymentId!,
                StripePaymentService.ToMinorUnits(amount),
                $"{PaymentConstants.RefundKeyPrefix}{payment.Id}-{payment.ExternalPaymentId}",
                cancellationToken);

            payment.Status = PaymentStatus.Refunded;
            payment.RefundedAmount = refund.AmountMinor / (decimal)PaymentConstants.MinorUnitsPerUnit;
            payment.ExternalRefundId = refund.Id;
            payment.RefundedAt = now;

            var refundText = $"{payment.RefundedAmount.ToString("0.00", CultureInfo.InvariantCulture)} {CurrencyLabels.For(payment.Currency)}";
            StageCancelNotifications(clientPlan, actor, reason, rejected, paid: true);
            notifications.Stage(
                clientPlan.ClientId,
                NotificationType.PaymentRefunded,
                NotificationMessages.PaymentRefundedTitle,
                NotificationMessages.PaymentRefundedBody(clientPlan.Plan.Name, refundText),
                clientPlan.Id);
            await SaveClaimAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return refundText;
        }
        catch
        {
            notifications.DiscardStaged();
            await transaction.RollbackAsync(CancellationToken.None);
            context.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task CancelUnpaidAsync(
        ClientPlan clientPlan,
        Payment? payment,
        ClientPlanActor actor,
        string reason,
        bool rejected,
        CancellationToken cancellationToken)
    {
        stateMachine.Apply(clientPlan, ClientPlanStatus.Cancelled, actor, reason);

        if (payment is { Status: PaymentStatus.Pending })
        {
            // The open payment can no longer be paid. When it was paid a moment ago, this purchase is paid now.
            if (payment.ExternalPaymentId is not null)
            {
                await CancelIntentAsync(payment.ExternalPaymentId, cancellationToken);
            }

            payment.Status = PaymentStatus.Failed;
        }

        StageCancelNotifications(clientPlan, actor, reason, rejected, paid: false);
        await SaveClaimAsync(cancellationToken);
    }

    // The client always hears about it. The trainer only hears about a paid request that somebody else ended,
    // because an unpaid purchase is not a request to the trainer and a trainer knows what they decided themselves.
    private void StageCancelNotifications(ClientPlan clientPlan, ClientPlanActor actor, string reason, bool rejected, bool paid)
    {
        var planName = clientPlan.Plan.Name;
        var trimmedReason = reason.Trim();
        var byWhom = ClientPlanMessages.ActorLabel(actor.Role);

        notifications.Stage(
            clientPlan.ClientId,
            rejected ? NotificationType.PlanRejected : NotificationType.PlanCancelled,
            rejected ? NotificationMessages.PlanRejectedTitle : NotificationMessages.PlanCancelledTitle,
            rejected
                ? NotificationMessages.PlanRejectedBody(planName, trimmedReason)
                : NotificationMessages.PlanCancelledBody(planName, byWhom, trimmedReason),
            clientPlan.Id);

        if (paid && actor.Role != AppRoles.Trainer && clientPlan.Plan.TrainerId is { } trainerId)
        {
            notifications.Stage(
                trainerId,
                NotificationType.PlanCancelled,
                NotificationMessages.PlanCancelledTitle,
                NotificationMessages.PlanCancelledBody(planName, byWhom, trimmedReason),
                clientPlan.Id);
        }
    }

    private async Task CancelIntentAsync(string externalId, CancellationToken cancellationToken)
    {
        try
        {
            await payments.CancelIntentAsync(externalId, cancellationToken);
        }
        catch (BusinessException)
        {
            var intent = await payments.GetIntentAsync(externalId, cancellationToken);
            if (intent.State == PaymentIntentState.Succeeded)
            {
                throw new ConflictException(ClientPlanMessages.PaidMeanwhile);
            }

            // An intent cancelled by an earlier attempt that failed to save is what this call wants.
            if (intent.State != PaymentIntentState.Canceled)
            {
                throw;
            }
        }
    }

    private async Task<(ClientPlan ClientPlan, Payment? Payment)> LoadAsync(int id, CancellationToken cancellationToken)
    {
        var clientPlan = await ApplyVisibility(context.ClientPlans.Include(item => item.Plan), forActions: true)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException(ClientPlanMessages.NotFound);

        var payment = await context.Payments
            .Where(item => item.ClientPlanId == id)
            .OrderByDescending(item => item.Id)
            .FirstOrDefaultAsync(cancellationToken);
        return (clientPlan, payment);
    }

    private static void EnsurePaid(Payment? payment)
    {
        if (payment?.Status != PaymentStatus.Completed)
        {
            throw new BusinessException(ClientPlanMessages.NotPaid);
        }
    }

    private async Task SaveClaimAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another request changed the purchase or its payment between the read and the save.
            notifications.DiscardStaged();
            throw new ConflictException(ClientPlanMessages.ChangedMeanwhile);
        }
    }

    // Every field of every set is copied, so the client's plan is exactly what the trainer sold.
    private async Task<Plan> CopyPlanAsync(int sourcePlanId, CancellationToken cancellationToken)
    {
        var source = await context.Plans
            .AsNoTracking()
            .AsSplitQuery()
            .Include(plan => plan.Workouts).ThenInclude(workout => workout.Exercises).ThenInclude(exercise => exercise.Sets)
            .SingleOrDefaultAsync(plan => plan.Id == sourcePlanId, cancellationToken)
            ?? throw new NotFoundException(ClientPlanMessages.PlanSourceMissing);

        return new Plan
        {
            TrainerId = source.TrainerId,
            Name = source.Name,
            Description = source.Description,
            SplitTypeId = source.SplitTypeId,
            DurationWeeks = source.DurationWeeks,
            Price = source.Price,
            ImagePath = source.ImagePath,
            IsTemplate = false,
            SourcePlanId = source.Id,
            IsPublished = false,
            IsDeleted = false,
            CreatedAt = DateTime.UtcNow,
            Workouts = source.Workouts
                .OrderBy(workout => workout.Order).ThenBy(workout => workout.Id)
                .Select(workout => new PlanWorkout
                {
                    Name = workout.Name,
                    Order = workout.Order,
                    Exercises = workout.Exercises
                        .OrderBy(exercise => exercise.Order).ThenBy(exercise => exercise.Id)
                        .Select(exercise => new PlanExercise
                        {
                            ExerciseId = exercise.ExerciseId,
                            Order = exercise.Order,
                            Sets = exercise.Sets
                                .OrderBy(set => set.Order).ThenBy(set => set.Id)
                                .Select(set => new PlanExerciseSet
                                {
                                    Order = set.Order,
                                    SetType = set.SetType,
                                    TargetReps = set.TargetReps,
                                    TargetRepsMax = set.TargetRepsMax,
                                    TargetRir = set.TargetRir,
                                    IsUnilateral = set.IsUnilateral,
                                })
                                .ToList(),
                        })
                        .ToList(),
                })
                .ToList(),
        };
    }
}
