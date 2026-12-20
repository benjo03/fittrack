using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Dtos.Verification;

public sealed class TrainerVerificationFilter
{
    public TrainerVerificationStatus? Status { get; init; }

    [StringLength(FieldLengths.Name, ErrorMessage = ValidationMessages.SearchLength)]
    public string? Search { get; init; }
}
