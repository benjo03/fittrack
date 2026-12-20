using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Users;

// No current password: the admin sets a new one for another user.
public sealed class AdminChangePasswordRequest
{
    [Required(ErrorMessage = ValidationMessages.Required)]
    [RegularExpression(ValidationRules.PasswordPattern, ErrorMessage = ValidationMessages.Password)]
    public string NewPassword { get; init; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    [Compare(nameof(NewPassword), ErrorMessage = ValidationMessages.PasswordsDoNotMatch)]
    public string ConfirmPassword { get; init; } = string.Empty;
}
