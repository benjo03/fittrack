using Microsoft.EntityFrameworkCore;
using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.Payments;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.Notifications;
using FitTrack.Contracts.Messaging;

namespace FitTrack.Api.Services.Payments;

public sealed partial class ClientPlanPaymentService
{
    // Called by the app after the payment sheet. The client only says "check": the server asks Stripe.
    public async Task<PaymentStatusResponse> VerifyAsync(int paymentId, CancellationToken cancellationToken)
    {
        var clientId = currentUser.UserId;
        var payment = await context.Payments
            .SingleOrDefaultAsync(item => item.Id == paymentId && item.ClientPlan.ClientId == clientId, cancellationToken)
            ?? throw new NotFoundException(PaymentMessages.NotFound);

        if (payment.Status == PaymentStatus.Pending && payment.ExternalPaymentId is not null)
        {
            var intent = await payments.GetIntentAsync(payment.ExternalPaymentId, cancellationToken);
            if (intent.State == PaymentIntentState.Succeeded)
            {
                await CompleteAsync(payment, intent, cancellationToken);
            }
        }

        return new PaymentStatusResponse(payment.Id, payment.ClientPlanId, payment.Status, payment.Status == PaymentStatus.Completed);
    }

    public async Task HandleWebhookAsync(string payload, string? signatureHeader, CancellationToken cancellationToken)
    {
        var intent = payments.ReadSucceededEvent(payload, signatureHeader);
        if (intent is null)
        {
            return;
        }

        var payment = await context.Payments.SingleOrDefaultAsync(item => item.ExternalPaymentId == intent.Id, cancellationToken);
        if (payment is null)
        {
            logger.LogWarning("A paid intent {IntentId} has no payment in the database", intent.Id);
            return;
        }

        await CompleteAsync(payment, intent, cancellationToken);
    }

    // The one place where a payment becomes Completed. Verify and the webhook both end here, and the status is a
    // concurrency token, so when both arrive together only one save wins and only the winner sends the receipt.
    private async Task<bool> CompleteAsync(Payment payment, PaymentIntentInfo intent, CancellationToken cancellationToken)
    {
        if (payment.Status != PaymentStatus.Pending)
        {
            return false;
        }

        if (intent.AmountMinor != StripePaymentService.ToMinorUnits(payment.Amount)
            || !string.Equals(intent.Currency, payment.Currency, StringComparison.OrdinalIgnoreCase))
        {
            logger.LogError("Paid amount of payment {PaymentId} does not match the stored amount", payment.Id);
            throw new BusinessException(PaymentMessages.AmountMismatch);
        }

        payment.Status = PaymentStatus.Completed;
        payment.PaidAt = DateTime.UtcNow;
        await StagePaymentNotificationsAsync(payment, cancellationToken);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // The other path completed it first, and it stored the notifications.
            notifications.DiscardStaged();
            await context.Entry(payment).ReloadAsync(cancellationToken);
            return false;
        }

        await notifications.PushStagedAsync(cancellationToken);

        logger.LogInformation("Payment {PaymentId} of purchase {ClientPlanId} is completed", payment.Id, payment.ClientPlanId);
        await SendReceiptAsync(payment, cancellationToken);
        return true;
    }

    // The client sees the payment, and the trainer sees a new paid request (an unpaid purchase is not one).
    private async Task StagePaymentNotificationsAsync(Payment payment, CancellationToken cancellationToken)
    {
        var purchase = await context.ClientPlans
            .AsNoTracking()
            .Where(item => item.Id == payment.ClientPlanId)
            .Select(item => new
            {
                item.ClientId,
                ClientName = item.Client.FirstName + " " + item.Client.LastName,
                PlanName = item.Plan.Name,
                item.Plan.TrainerId,
            })
            .SingleAsync(cancellationToken);

        notifications.Stage(
            purchase.ClientId,
            NotificationType.PaymentCompleted,
            NotificationMessages.PaymentCompletedTitle,
            NotificationMessages.PaymentCompletedBody(purchase.PlanName),
            payment.ClientPlanId);

        if (purchase.TrainerId is { } trainerId)
        {
            notifications.Stage(
                trainerId,
                NotificationType.PlanPurchased,
                NotificationMessages.PlanPurchasedTitle,
                NotificationMessages.PlanPurchasedBody(purchase.ClientName, purchase.PlanName),
                payment.ClientPlanId);
        }
    }

    private async Task SendReceiptAsync(Payment payment, CancellationToken cancellationToken)
    {
        var buyer = await context.ClientPlans
            .AsNoTracking()
            .Where(item => item.Id == payment.ClientPlanId)
            .Select(item => new { item.Client.Email, item.Client.FirstName, PlanName = item.Plan.Name })
            .SingleAsync(cancellationToken);

        var message = new EmailMessage(
            buyer.Email,
            EmailTexts.PaymentReceiptSubject,
            EmailTexts.PaymentReceiptBody(
                buyer.FirstName,
                buyer.PlanName,
                payment.Amount,
                CurrencyLabels.For(payment.Currency),
                payment.PaidAt!.Value));

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(AuthConstants.EmailPublishTimeoutSeconds));
        try
        {
            await emailPublisher.PublishAsync(message, timeout.Token);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            // The payment is already saved and must stay, so a missing receipt is only logged.
            logger.LogError(exception, "Receipt e-mail of payment {PaymentId} could not be published", payment.Id);
        }
    }
}
