using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Auth;

// Fields shared by both registrations. There is deliberately no role: the endpoint decides it.
public abstract class RegisterRequest
{
    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(FieldLengths.Username, MinimumLength = ValidationRules.UsernameMinLength, ErrorMessage = ValidationMessages.Username)]
    [RegularExpression(ValidationRules.UsernamePattern, ErrorMessage = ValidationMessages.Username)]
    public string Username { get; init; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(FieldLengths.Email, ErrorMessage = ValidationMessages.Email)]
    [RegularExpression(ValidationRules.EmailPattern, ErrorMessage = ValidationMessages.Email)]
    public string Email { get; init; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    [RegularExpression(ValidationRules.PasswordPattern, ErrorMessage = ValidationMessages.Password)]
    public string Password { get; init; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    [Compare(nameof(Password), ErrorMessage = ValidationMessages.PasswordsDoNotMatch)]
    public string ConfirmPassword { get; init; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(FieldLengths.PersonName, ErrorMessage = ValidationMessages.PersonName)]
    public string FirstName { get; init; } = string.Empty;

    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(FieldLengths.PersonName, ErrorMessage = ValidationMessages.PersonName)]
    public string LastName { get; init; } = string.Empty;

    [StringLength(FieldLengths.PhoneNumber, ErrorMessage = ValidationMessages.Phone)]
    [RegularExpression(ValidationRules.PhonePattern, ErrorMessage = ValidationMessages.Phone)]
    public string? PhoneNumber { get; init; }
}
