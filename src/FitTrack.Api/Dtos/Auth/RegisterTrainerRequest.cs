using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Auth;

public sealed class RegisterTrainerRequest : RegisterRequest
{
    // The admin verifies a trainer from this text.
    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(FieldLengths.Bio, ErrorMessage = ValidationMessages.Bio)]
    public string Bio { get; init; } = string.Empty;
}
