using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Payments;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Options;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Messaging;
using FitTrack.Api.Services.Notifications;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Services.Payments;

// Purchase and payment confirmation live in one class because both change the same two rows and one operation
// must never call another service that saves. Purchase is in this file, confirmation in
// ClientPlanPaymentService.Confirmation.cs.
public sealed partial class ClientPlanPaymentService(
    FitTrackDbContext context,
    ICurrentUserService currentUser,
    IPaymentService payments,
    IClientPlanStateMachine stateMachine,
    IEmailPublisher emailPublisher,
    INotificationService notifications,
    IOptions<PaymentOptions> options,
    ILogger<ClientPlanPaymentService> logger) : IClientPlanPaymentService
{
    private const int SqlDuplicateIndexRow = 2601;
    private const int SqlDuplicateKey = 2627;

    public async Task<PurchaseResponse> PurchaseAsync(PurchaseRequest request, CancellationToken cancellationToken)
    {
        var clientId = currentUser.UserId;
        var plan = await context.Plans
            .AsNoTracking()
            .Where(item => item.Id == request.PlanId && item.IsTemplate && item.IsPublished && !item.IsDeleted && item.Trainer!.IsActive)
            .Select(item => new { item.Id, item.Price })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(PaymentMessages.PlanNotAvailable);

        var existing = await context.ClientPlans
            .SingleOrDefaultAsync(
                item => item.ClientId == clientId && item.PlanId == plan.Id && ClientPlanStatusGroups.Active.Contains(item.Status),
                cancellationToken);

        if (existing is not null)
        {
            var reused = await ResolveExistingAsync(existing, clientId, cancellationToken);
            if (reused is not null)
            {
                return reused;
            }
        }

        return await CreateAsync(clientId, plan.Id, plan.Price, cancellationToken);
    }

    // Returns the purchase to continue, or null when the old unpaid one was replaced and a new one may be made.
    private async Task<PurchaseResponse?> ResolveExistingAsync(ClientPlan existing, int clientId, CancellationToken cancellationToken)
    {
        var payment = await context.Payments
            .Where(item => item.ClientPlanId == existing.Id)
            .OrderByDescending(item => item.Id)
            .FirstAsync(cancellationToken);

        if (existing.Status == ClientPlanStatus.Confirmed || payment.Status == PaymentStatus.Completed)
        {
            throw new ConflictException(PaymentMessages.AlreadyPurchased);
        }

        var intent = await payments.GetIntentAsync(payment.ExternalPaymentId!, cancellationToken);
        await EnsureNotPaidInTheMeantimeAsync(payment, intent, cancellationToken);

        var isFresh = DateTime.UtcNow - existing.CreatedAt < PaymentConstants.UnpaidPurchaseLifetime;
        if (intent.State == PaymentIntentState.Open && isFresh)
        {
            return ToResponse(existing.Id, payment, intent.ClientSecret!);
        }

        if (intent.State == PaymentIntentState.Open)
        {
            await CancelIntentAsync(payment, cancellationToken);
        }

        payment.Status = PaymentStatus.Failed;
        stateMachine.Apply(
            existing,
            ClientPlanStatus.Cancelled,
            new ClientPlanActor(clientId, AppRoles.Client),
            PaymentMessages.UnpaidPurchaseExpiredReason);
        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Unpaid purchase {ClientPlanId} was replaced by a new attempt", existing.Id);
        return null;
    }

    // A client who paid but whose app never called verify must not be charged twice.
    private async Task EnsureNotPaidInTheMeantimeAsync(Payment payment, PaymentIntentInfo intent, CancellationToken cancellationToken)
    {
        if (intent.State == PaymentIntentState.Succeeded)
        {
            await CompleteAsync(payment, intent, cancellationToken);
            throw new ConflictException(PaymentMessages.AlreadyPaid);
        }
    }

    private async Task CancelIntentAsync(Payment payment, CancellationToken cancellationToken)
    {
        try
        {
            await payments.CancelIntentAsync(payment.ExternalPaymentId!, cancellationToken);
        }
        catch (BusinessException)
        {
            // Cancelling fails when the intent was paid at the same moment: look again before giving up.
            var intent = await payments.GetIntentAsync(payment.ExternalPaymentId!, cancellationToken);
            await EnsureNotPaidInTheMeantimeAsync(payment, intent, cancellationToken);
            throw;
        }
    }

    private async Task<PurchaseResponse> CreateAsync(int clientId, int planId, decimal price, CancellationToken cancellationToken)
    {
        var currency = options.Value.Currency;
        var now = DateTime.UtcNow;

        // The Stripe call is inside the transaction: when it fails nothing is saved.
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var clientPlan = new ClientPlan
        {
            ClientId = clientId,
            PlanId = planId,
            Status = ClientPlanStatus.Pending,
            CreatedAt = now,
        };
        var payment = new Payment
        {
            ClientPlan = clientPlan,
            Amount = price,
            Currency = currency,
            Status = PaymentStatus.Pending,
            Provider = PaymentProvider.Stripe,
            CreatedAt = now,
        };
        context.Payments.Add(payment);

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: SqlDuplicateIndexRow or SqlDuplicateKey })
        {
            // Two purchases of the same plan at the same moment: the unique index lets only one through.
            throw new ConflictException(PaymentMessages.AlreadyPurchased);
        }

        var intent = await payments.CreateIntentAsync(
            new CreatePaymentIntentRequest(price, currency, clientPlan.Id, payment.Id),
            cancellationToken);
        payment.ExternalPaymentId = intent.Id;
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        logger.LogInformation("Client {ClientId} started the purchase {ClientPlanId} of plan {PlanId}", clientId, clientPlan.Id, planId);
        return ToResponse(clientPlan.Id, payment, intent.ClientSecret!);
    }

    private PurchaseResponse ToResponse(int clientPlanId, Payment payment, string clientSecret) => new(
        clientPlanId,
        payment.Id,
        clientSecret,
        options.Value.StripePublishableKey,
        payment.Amount,
        payment.Currency);
}
