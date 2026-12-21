using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Users;

public sealed class ProfileImageRequest
{
    [Required(ErrorMessage = ImageMessages.Required)]
    public IFormFile? File { get; init; }
}
