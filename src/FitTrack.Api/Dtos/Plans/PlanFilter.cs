using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Plans;

// Filters of the trainer's own plan list.
public sealed class PlanFilter
{
    [StringLength(FieldLengths.Name, ErrorMessage = ValidationMessages.SearchLength)]
    public string? Search { get; init; }

    public bool? IsPublished { get; init; }
}
