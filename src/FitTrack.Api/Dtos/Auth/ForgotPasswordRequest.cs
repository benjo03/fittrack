using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Auth;

public sealed class ForgotPasswordRequest
{
    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(FieldLengths.Email, ErrorMessage = ValidationMessages.Email)]
    [RegularExpression(ValidationRules.EmailPattern, ErrorMessage = ValidationMessages.Email)]
    public string Email { get; init; } = string.Empty;
}
