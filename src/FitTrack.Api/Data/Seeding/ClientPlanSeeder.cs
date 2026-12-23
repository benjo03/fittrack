using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Payments;
using FitTrack.Api.Services.Plans;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Data.Seeding;

// Demo purchases from the main trainer: a confirmed one of the main client, so that the trainer's client screens
// have something to show, and two completed ones, one still to be rated and one with a review. No money moved: the
// payment row only marks a purchase as paid, and a cancel records the refund without calling the provider, because
// its reference starts with the seed prefix.
public static class ClientPlanSeeder
{
    public const string TrainerUsername = "trainer";
    public const string ReviewingClientUsername = "client2";

    // Each marks its seeded payment, so a purchase is added only once, also after its status changed.
    public const string ExternalPaymentId = PaymentConstants.SeedReferencePrefix + "client_plan";
    public const string CompletedExternalPaymentId = PaymentConstants.SeedReferencePrefix + "client_plan_completed";
    public const string ReviewedExternalPaymentId = PaymentConstants.SeedReferencePrefix + "client_plan_reviewed";

    private const int DaysSinceLastDay = 3;
    private const int ReviewRating = 5;
    private const string ReviewComment = "Jasan raspored treninga i dobro odabrane vježbe.";

    public static async Task SeedAsync(FitTrackDbContext context, string currency, CancellationToken cancellationToken)
    {
        var users = await context.Users
            .Where(user => user.Username == TrainerUsername
                || user.Username == HealthLogSeeder.Username
                || user.Username == ReviewingClientUsername)
            .Select(user => new { user.Id, user.Username })
            .ToDictionaryAsync(user => user.Username, user => user.Id, cancellationToken);
        if (!users.TryGetValue(TrainerUsername, out var trainerId))
        {
            return;
        }

        if (users.TryGetValue(HealthLogSeeder.Username, out var clientId))
        {
            await SeedConfirmedAsync(context, trainerId, clientId, currency, cancellationToken);
            await SeedCompletedAsync(context, trainerId, clientId, currency, CompletedExternalPaymentId, false, cancellationToken);
        }

        if (users.TryGetValue(ReviewingClientUsername, out var reviewerId))
        {
            await SeedCompletedAsync(context, trainerId, reviewerId, currency, ReviewedExternalPaymentId, true, cancellationToken);
        }
    }

    private static async Task SeedConfirmedAsync(
        FitTrackDbContext context,
        int trainerId,
        int clientId,
        string currency,
        CancellationToken cancellationToken)
    {
        if (await IsSeededAsync(context, ExternalPaymentId, cancellationToken)
            || await context.ClientPlans.AnyAsync(
                item => item.ClientId == clientId
                    && item.Plan.TrainerId == trainerId
                    && item.Status == ClientPlanStatus.Confirmed,
                cancellationToken))
        {
            return;
        }

        // A plan the client has an open purchase of cannot be bought again.
        var source = await SourcePlans(context, trainerId)
            .Where(plan => !context.ClientPlans.Any(item => item.ClientId == clientId
                && item.PlanId == plan.Id
                && item.Status == ClientPlanStatus.Pending))
            .FirstOrDefaultAsync(cancellationToken);
        if (source is null)
        {
            return;
        }

        AddConfirmed(context, source, trainerId, clientId, currency, ExternalPaymentId, DateTime.UtcNow);
        await context.SaveChangesAsync(cancellationToken);
    }

    // A purchase that went the whole way: confirmed by the trainer, then completed by the client after its last day,
    // which was a few days before the seeding.
    private static async Task SeedCompletedAsync(
        FitTrackDbContext context,
        int trainerId,
        int clientId,
        string currency,
        string externalPaymentId,
        bool withReview,
        CancellationToken cancellationToken)
    {
        if (await IsSeededAsync(context, externalPaymentId, cancellationToken))
        {
            return;
        }

        // A plan this client never bought, so the demo lists show different plans.
        var source = await SourcePlans(context, trainerId)
            .Where(plan => plan.IsPublished
                && !context.ClientPlans.Any(item => item.ClientId == clientId && item.PlanId == plan.Id))
            .FirstOrDefaultAsync(cancellationToken);
        if (source is null)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var lastDay = DateOnly.FromDateTime(now).AddDays(-DaysSinceLastDay);
        var firstDay = lastDay.AddDays(1 - (source.DurationWeeks!.Value * ClientPlanStateMachine.DaysPerWeek));
        var confirmedAt = firstDay.ToDateTime(TimeOnly.FromDateTime(now), DateTimeKind.Utc);
        var completedAt = lastDay.AddDays(1).ToDateTime(TimeOnly.FromDateTime(now), DateTimeKind.Utc);

        var clientPlan = AddConfirmed(context, source, trainerId, clientId, currency, externalPaymentId, confirmedAt);
        clientPlan.StartDate = firstDay;
        clientPlan.EndDate = lastDay;
        new ClientPlanStateMachine(context).Apply(
            clientPlan, ClientPlanStatus.Completed, new ClientPlanActor(clientId, AppRoles.Client), reason: null);
        clientPlan.CompletedAt = completedAt;
        foreach (var change in context.ClientPlanStatusChanges.Local.Where(change => change.ClientPlan == clientPlan))
        {
            change.ChangedAt = change.ToStatus == ClientPlanStatus.Completed ? completedAt : confirmedAt;
        }

        if (withReview)
        {
            context.Reviews.Add(new Review
            {
                ClientPlan = clientPlan,
                Rating = ReviewRating,
                Comment = ReviewComment,
                CreatedAt = completedAt,
            });
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static Task<bool> IsSeededAsync(
        FitTrackDbContext context,
        string externalPaymentId,
        CancellationToken cancellationToken) =>
        context.Payments.AnyAsync(payment => payment.ExternalPaymentId == externalPaymentId, cancellationToken);

    private static IQueryable<Plan> SourcePlans(FitTrackDbContext context, int trainerId) => context.Plans
        .AsSplitQuery()
        .Include(plan => plan.Workouts).ThenInclude(workout => workout.Exercises).ThenInclude(exercise => exercise.Sets)
        .Where(plan => plan.TrainerId == trainerId && plan.IsTemplate && !plan.IsDeleted && plan.Workouts.Any())
        .OrderBy(plan => plan.Id);

    // Bought and paid at the given moment, then accepted by the trainer, who gives the client a personal copy.
    private static ClientPlan AddConfirmed(
        FitTrackDbContext context,
        Plan source,
        int trainerId,
        int clientId,
        string currency,
        string externalPaymentId,
        DateTime at)
    {
        var clientPlan = new ClientPlan
        {
            ClientId = clientId,
            Plan = source,
            Status = ClientPlanStatus.Pending,
            CreatedAt = at,
        };
        new ClientPlanStateMachine(context).Apply(
            clientPlan, ClientPlanStatus.Confirmed, new ClientPlanActor(trainerId, AppRoles.Trainer), reason: null);
        clientPlan.ApprovedAt = at;
        clientPlan.PersonalPlan = PlanCopier.Copy(source);
        foreach (var change in context.ClientPlanStatusChanges.Local.Where(change => change.ClientPlan == clientPlan))
        {
            change.ChangedAt = at;
        }

        context.Payments.Add(new Payment
        {
            ClientPlan = clientPlan,
            Amount = source.Price,
            Currency = currency,
            Status = PaymentStatus.Completed,
            Provider = PaymentProvider.Stripe,
            ExternalPaymentId = externalPaymentId,
            CreatedAt = at,
            PaidAt = at,
        });
        return clientPlan;
    }
}
