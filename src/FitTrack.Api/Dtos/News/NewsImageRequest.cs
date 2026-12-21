using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.News;

public sealed class NewsImageRequest
{
    [Required(ErrorMessage = ImageMessages.Required)]
    public IFormFile? File { get; init; }
}
