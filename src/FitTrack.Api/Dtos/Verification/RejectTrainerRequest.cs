using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Verification;

public sealed class RejectTrainerRequest
{
    [Required(ErrorMessage = ValidationMessages.ReasonRequired)]
    [StringLength(FieldLengths.Reason, ErrorMessage = ValidationMessages.ReasonLength)]
    public string Reason { get; init; } = string.Empty;
}
