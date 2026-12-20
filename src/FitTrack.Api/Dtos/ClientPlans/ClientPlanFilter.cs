using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Dtos.ClientPlans;

public sealed class ClientPlanFilter
{
    public ClientPlanStatus? Status { get; init; }

    // Matches the plan name and the first and last name of the client and of the trainer.
    [StringLength(FieldLengths.Name, ErrorMessage = ValidationMessages.SearchLength)]
    public string? Search { get; init; }
}
