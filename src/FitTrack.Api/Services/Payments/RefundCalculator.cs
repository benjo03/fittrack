using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Services.Payments;

// The one place that decides how much of a payment is given back. Today every cancel of a paid plan refunds
// what was actually charged and not yet refunded, whatever the status was. A proportional rule for a Confirmed
// plan would change only this method.
public static class RefundCalculator
{
    public static decimal Calculate(Payment payment, ClientPlanStatus statusBeforeCancel, DateTime nowUtc) =>
        payment.Amount - payment.RefundedAmount;
}
