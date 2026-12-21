using System.ComponentModel.DataAnnotations;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Chat;

public sealed class SendMessageRequest
{
    [Required(ErrorMessage = ChatMessages.ContentRequired)]
    [StringLength(FieldLengths.MessageContent, ErrorMessage = ChatMessages.ContentLength)]
    public string Content { get; init; } = string.Empty;
}
