using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Payments;
using FitTrack.Api.Services.Plans;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Data.Seeding;

// One confirmed purchase of the main client from the main trainer, so that the trainer's client screens have
// something to show. No money moved: the payment row only marks the purchase as paid, and cancelling it records
// the refund without calling the provider, because its reference starts with the seed prefix.
public static class ClientPlanSeeder
{
    public const string TrainerUsername = "trainer";

    // Marks the seeded payment, so the purchase is added only once, also after it was cancelled or completed.
    public const string ExternalPaymentId = PaymentConstants.SeedReferencePrefix + "client_plan";

    public static async Task SeedAsync(FitTrackDbContext context, string currency, CancellationToken cancellationToken)
    {
        if (await context.Payments.AnyAsync(payment => payment.ExternalPaymentId == ExternalPaymentId, cancellationToken))
        {
            return;
        }

        var users = await context.Users
            .Where(user => user.Username == TrainerUsername || user.Username == HealthLogSeeder.Username)
            .Select(user => new { user.Id, user.Username })
            .ToListAsync(cancellationToken);
        var trainer = users.SingleOrDefault(user => user.Username == TrainerUsername);
        var client = users.SingleOrDefault(user => user.Username == HealthLogSeeder.Username);
        if (trainer is null || client is null
            || await context.ClientPlans.AnyAsync(
                item => item.ClientId == client.Id
                    && item.Plan.TrainerId == trainer.Id
                    && item.Status == ClientPlanStatus.Confirmed,
                cancellationToken))
        {
            return;
        }

        // A plan the client has an open purchase of cannot be bought again.
        var source = await context.Plans
            .AsSplitQuery()
            .Include(plan => plan.Workouts).ThenInclude(workout => workout.Exercises).ThenInclude(exercise => exercise.Sets)
            .Where(plan => plan.TrainerId == trainer.Id
                && plan.IsTemplate
                && !plan.IsDeleted
                && plan.Workouts.Any()
                && !context.ClientPlans.Any(item => item.ClientId == client.Id
                    && item.PlanId == plan.Id
                    && item.Status == ClientPlanStatus.Pending))
            .OrderBy(plan => plan.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (source is null)
        {
            return;
        }

        var now = DateTime.UtcNow;
        var clientPlan = new ClientPlan
        {
            ClientId = client.Id,
            Plan = source,
            Status = ClientPlanStatus.Pending,
            CreatedAt = now,
        };
        new ClientPlanStateMachine(context).Apply(
            clientPlan, ClientPlanStatus.Confirmed, new ClientPlanActor(trainer.Id, AppRoles.Trainer), reason: null);
        clientPlan.PersonalPlan = PlanCopier.Copy(source);

        context.Payments.Add(new Payment
        {
            ClientPlan = clientPlan,
            Amount = source.Price,
            Currency = currency,
            Status = PaymentStatus.Completed,
            Provider = PaymentProvider.Stripe,
            ExternalPaymentId = ExternalPaymentId,
            CreatedAt = now,
            PaidAt = now,
        });
        await context.SaveChangesAsync(cancellationToken);
    }
}
