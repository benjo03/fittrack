using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Exercises;

public sealed class ExerciseFilter
{
    [StringLength(FieldLengths.Name, ErrorMessage = ValidationMessages.SearchLength)]
    public string? Search { get; init; }

    public int? MuscleGroupId { get; init; }

    public int? EquipmentTypeId { get; init; }
}
