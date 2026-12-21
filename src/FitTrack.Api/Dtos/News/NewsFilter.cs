using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.News;

public sealed class NewsFilter
{
    [StringLength(FieldLengths.Title, ErrorMessage = ValidationMessages.SearchLength)]
    public string? Search { get; init; }
}
