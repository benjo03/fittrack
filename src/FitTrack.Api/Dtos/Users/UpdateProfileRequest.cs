using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Validation;

namespace FitTrack.Api.Dtos.Users;

public sealed class UpdateProfileRequest
{
    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(FieldLengths.PersonName, ErrorMessage = ValidationMessages.PersonName)]
    public string FirstName { get; init; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(FieldLengths.PersonName, ErrorMessage = ValidationMessages.PersonName)]
    public string LastName { get; init; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(FieldLengths.Email, ErrorMessage = ValidationMessages.Email)]
    [RegularExpression(ValidationRules.EmailPattern, ErrorMessage = ValidationMessages.Email)]
    public string Email { get; init; } = string.Empty;

    [StringLength(FieldLengths.PhoneNumber, ErrorMessage = ValidationMessages.Phone)]
    [RegularExpression(ValidationRules.PhonePattern, ErrorMessage = ValidationMessages.Phone)]
    public string? PhoneNumber { get; init; }

    public Gender? Gender { get; init; }

    [AgeRange]
    public DateOnly? DateOfBirth { get; init; }

    [Range(ValidationRules.MinHeightCm, ValidationRules.MaxHeightCm, ErrorMessage = ValidationMessages.Height)]
    public int? HeightCm { get; init; }

    [StringLength(FieldLengths.Bio, ErrorMessage = ValidationMessages.Bio)]
    public string? Bio { get; init; }
}
