using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Auth;

// No password rules here: they apply only when a password is set.
public sealed class LoginRequest
{
    [Required(ErrorMessage = ValidationMessages.Required)]
    public string Username { get; init; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    public string Password { get; init; } = string.Empty;
}
