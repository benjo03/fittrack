using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Exercises;

public sealed class ExerciseImageRequest
{
    [Required(ErrorMessage = ImageMessages.Required)]
    public IFormFile? File { get; init; }
}
