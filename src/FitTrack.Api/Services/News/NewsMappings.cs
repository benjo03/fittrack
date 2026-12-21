using FitTrack.Api.Constants;
using FitTrack.Api.Dtos.News;
using FitTrack.Api.Entities;

namespace FitTrack.Api.Services.News;

// One list row as read from the database: only the start of the text is selected.
public sealed record NewsListRow(
    int Id,
    string Title,
    string ExcerptText,
    bool IsExcerptCut,
    string? ImagePath,
    DateTime PublishedAt);

public sealed record NewsDetailsRow(
    int Id,
    string Title,
    string Content,
    string? ImagePath,
    DateTime PublishedAt,
    string AuthorFirstName,
    string AuthorLastName);

// Mapping only: it never queries.
public static class NewsMappings
{
    public static NewsListItemResponse ToListItem(NewsListRow row, DateTime now) => new(
        row.Id,
        row.Title,
        row.IsExcerptCut ? row.ExcerptText.TrimEnd() + NewsMessages.ExcerptSuffix : row.ExcerptText,
        ImageUrl(row.Id, row.ImagePath),
        row.PublishedAt,
        row.PublishedAt > now);

    public static NewsResponse ToResponse(NewsDetailsRow row, DateTime now) => new(
        row.Id,
        row.Title,
        row.Content,
        ImageUrl(row.Id, row.ImagePath),
        row.PublishedAt,
        row.PublishedAt > now,
        $"{row.AuthorFirstName} {row.AuthorLastName}");

    // The file name changes with every upload, so the address changes and clients drop their cached bytes.
    public static string? ImageUrl(int id, string? imagePath) =>
        imagePath is null
            ? null
            : $"{ApiRoutes.News}/{id}/{ImageConstants.ImageSuffix}?v={Path.GetFileNameWithoutExtension(imagePath)}";

    public static IQueryable<NewsListRow> ToListRows(this IQueryable<Entities.News> query) =>
        query.Select(news => new NewsListRow(
            news.Id,
            news.Title,
            news.Content.Length > NewsMessages.ExcerptLength
                ? news.Content.Substring(0, NewsMessages.ExcerptLength)
                : news.Content,
            news.Content.Length > NewsMessages.ExcerptLength,
            news.ImagePath,
            news.PublishedAt));

    public static IQueryable<NewsDetailsRow> ToDetailsRows(this IQueryable<Entities.News> query) =>
        query.Select(news => new NewsDetailsRow(
            news.Id,
            news.Title,
            news.Content,
            news.ImagePath,
            news.PublishedAt,
            news.CreatedBy.FirstName,
            news.CreatedBy.LastName));
}
