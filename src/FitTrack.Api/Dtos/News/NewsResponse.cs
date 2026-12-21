namespace FitTrack.Api.Dtos.News;

public sealed record NewsResponse(
    int Id,
    string Title,
    string Content,
    string? ImageUrl,
    DateTime PublishedAt,
    bool IsScheduled,
    string AuthorName);
