using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Users;

public sealed class ChangePasswordRequest
{
    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(ValidationRules.PasswordMaxLength, ErrorMessage = ValidationMessages.PasswordTooLong)]
    public string CurrentPassword { get; init; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    [RegularExpression(ValidationRules.PasswordPattern, ErrorMessage = ValidationMessages.Password)]
    public string NewPassword { get; init; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    [Compare(nameof(NewPassword), ErrorMessage = ValidationMessages.PasswordsDoNotMatch)]
    public string ConfirmPassword { get; init; } = string.Empty;
}
