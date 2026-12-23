using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.TrainerClients;

public sealed class TrainerClientFilter
{
    // Matches the first and last name of the client and the plan name.
    [StringLength(FieldLengths.Name, ErrorMessage = ValidationMessages.SearchLength)]
    public string? Search { get; init; }
}
