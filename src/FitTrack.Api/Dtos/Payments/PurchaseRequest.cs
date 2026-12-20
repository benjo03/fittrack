using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Payments;

// The price is never sent by the client: the server reads it from the plan.
public sealed class PurchaseRequest
{
    [Range(1, int.MaxValue, ErrorMessage = PaymentMessages.PlanRequired)]
    public int PlanId { get; init; }
}
