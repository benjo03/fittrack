using FitTrack.Api.Data;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Services.Payments;

// "Paid" means one thing everywhere: the ClientPlan has a Completed payment. A Pending ClientPlan can be unpaid
// or paid; the trainer requests of step 3.5 must list only the paid ones.
public static class PaymentQueries
{
    public static IQueryable<int> PaidClientPlanIds(FitTrackDbContext context) =>
        context.Payments
            .Where(payment => payment.Status == PaymentStatus.Completed)
            .Select(payment => payment.ClientPlanId);
}
