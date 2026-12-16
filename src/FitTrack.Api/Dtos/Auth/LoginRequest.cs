using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Auth;

// No password rules here: they apply only when a password is set. The maximums only bound the input.
public sealed class LoginRequest
{
    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(ValidationRules.UsernameMaxLength, ErrorMessage = ValidationMessages.UsernameTooLong)]
    public string Username { get; init; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(ValidationRules.PasswordMaxLength, ErrorMessage = ValidationMessages.PasswordTooLong)]
    public string Password { get; init; } = string.Empty;
}
