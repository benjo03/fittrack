namespace FitTrack.Api.Dtos.News;

// The start of the text only. ImageUrl is a path on this API, never the image itself.
// IsScheduled is true while PublishedAt is still in the future; only an Admin ever sees such an item.
public sealed record NewsListItemResponse(
    int Id,
    string Title,
    string Excerpt,
    string? ImageUrl,
    DateTime PublishedAt,
    bool IsScheduled);
