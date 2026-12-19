using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Exercises;

public sealed class ExerciseRequest
{
    private string _name = string.Empty;
    private string? _description;

    // Trimmed on binding, so "Čučanj " equals "Čučanj" in the uniqueness check.
    [Required(ErrorMessage = ValidationMessages.ReferenceNameRequired)]
    [StringLength(FieldLengths.Name, MinimumLength = ExerciseMessages.NameMinLength, ErrorMessage = ExerciseMessages.NameLength)]
    public string Name
    {
        get => _name;
        init => _name = value?.Trim() ?? string.Empty;
    }

    [Range(1, int.MaxValue, ErrorMessage = ExerciseMessages.MuscleGroupRequired)]
    public int MuscleGroupId { get; init; }

    [Range(1, int.MaxValue, ErrorMessage = ExerciseMessages.EquipmentTypeRequired)]
    public int EquipmentTypeId { get; init; }

    [StringLength(FieldLengths.Description, ErrorMessage = ExerciseMessages.DescriptionLength)]
    public string? Description
    {
        get => _description;
        init => _description = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
