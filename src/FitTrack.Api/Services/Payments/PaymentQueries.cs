using FitTrack.Api.Data;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Services.Payments;

// "Paid" means one thing everywhere: the ClientPlan has a Completed payment. A Pending ClientPlan can be unpaid
// or paid; a trainer only ever sees the paid ones. A refunded payment was paid too, so the trainer still sees the
// requests he rejected or cancelled.
public static class PaymentQueries
{
    public static IQueryable<int> PaidClientPlanIds(FitTrackDbContext context) =>
        context.Payments
            .Where(payment => payment.Status == PaymentStatus.Completed)
            .Select(payment => payment.ClientPlanId);

    // Money that was paid, whether or not some of it was given back later.
    public static IQueryable<Payment> PaidPayments(FitTrackDbContext context) =>
        context.Payments
            .Where(payment => payment.Status == PaymentStatus.Completed || payment.Status == PaymentStatus.Refunded);

    public static IQueryable<int> PaidOrRefundedClientPlanIds(FitTrackDbContext context) =>
        PaidPayments(context).Select(payment => payment.ClientPlanId);
}
