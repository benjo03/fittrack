using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.News;

public sealed class NewsRequest
{
    private string _title = string.Empty;
    private string _content = string.Empty;

    [Required(ErrorMessage = NewsMessages.TitleRequired)]
    [StringLength(FieldLengths.Title, ErrorMessage = NewsMessages.TitleLength)]
    public string Title
    {
        get => _title;
        init => _title = value?.Trim() ?? string.Empty;
    }

    [Required(ErrorMessage = NewsMessages.ContentRequired)]
    [StringLength(FieldLengths.NewsContent, ErrorMessage = NewsMessages.ContentLength)]
    public string Content
    {
        get => _content;
        init => _content = value?.Trim() ?? string.Empty;
    }

    // A moment in time. A value with an offset or a trailing Z is converted to UTC; a value without either is read as UTC.
    [Required(ErrorMessage = NewsMessages.PublishedAtRequired)]
    public DateTime? PublishedAt { get; init; }
}
