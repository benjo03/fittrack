using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.ClientPlans;

// Reject and cancel need a reason that is stored in the audit trail.
public sealed class ClientPlanReasonRequest
{
    [Required(ErrorMessage = ClientPlanMessages.ReasonRequired)]
    [StringLength(FieldLengths.Reason, ErrorMessage = ClientPlanMessages.ReasonLength)]
    public string Reason { get; init; } = string.Empty;
}
