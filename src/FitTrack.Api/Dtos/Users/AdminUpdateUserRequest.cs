using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Users;

// Contact data only: an admin edit must not overwrite the health data the user keeps in the profile.
public sealed class AdminUpdateUserRequest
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

    [StringLength(FieldLengths.Bio, ErrorMessage = ValidationMessages.Bio)]
    public string? Bio { get; init; }
}
