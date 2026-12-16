using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Auth;

public sealed class ResetPasswordRequest
{
    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(FieldLengths.Email, ErrorMessage = ValidationMessages.Email)]
    [RegularExpression(ValidationRules.EmailPattern, ErrorMessage = ValidationMessages.Email)]
    public string Email { get; init; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    [RegularExpression(ValidationRules.ResetCodePattern, ErrorMessage = ValidationMessages.ResetCodeFormat)]
    public string Code { get; init; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    [RegularExpression(ValidationRules.PasswordPattern, ErrorMessage = ValidationMessages.Password)]
    public string NewPassword { get; init; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    [Compare(nameof(NewPassword), ErrorMessage = ValidationMessages.PasswordsDoNotMatch)]
    public string ConfirmPassword { get; init; } = string.Empty;
}
