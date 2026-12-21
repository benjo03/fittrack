using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.News;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Files;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.News;

public sealed class NewsService(
    FitTrackDbContext context,
    ICurrentUserService currentUser,
    IImageStorage imageStorage,
    ILogger<NewsService> logger) : INewsService
{
    // An Admin sees every item; everyone else only those whose publish time has passed.
    private IQueryable<Entities.News> Visible(DateTime now) =>
        currentUser.IsInRole(AppRoles.Admin)
            ? context.News
            : context.News.Where(news => news.PublishedAt <= now);

    public async Task<PagedResult<NewsListItemResponse>> ListAsync(
        PagedRequest paging,
        NewsFilter filter,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var query = Visible(now).AsNoTracking();

        var term = filter.Search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            query = query.Where(news => news.Title.Contains(term));
        }

        var page = await query
            .OrderByDescending(news => news.PublishedAt)
            .ThenByDescending(news => news.Id)
            .ToListRows()
            .ToPagedResultAsync(paging, cancellationToken);

        return new PagedResult<NewsListItemResponse>
        {
            Items = page.Items.Select(row => NewsMappings.ToListItem(row, now)).ToList(),
            Page = page.Page,
            PageSize = page.PageSize,
            TotalCount = page.TotalCount,
        };
    }

    public Task<NewsResponse> GetAsync(int id, CancellationToken cancellationToken) =>
        ReadResponseAsync(id, cancellationToken);

    public async Task<NewsResponse> CreateAsync(NewsRequest request, CancellationToken cancellationToken)
    {
        var news = new Entities.News
        {
            Title = request.Title,
            Content = request.Content,
            PublishedAt = ToUtc(request.PublishedAt!.Value),
            CreatedById = currentUser.UserId,
        };
        context.News.Add(news);
        await context.SaveChangesAsync(cancellationToken);

        return await ReadResponseAsync(news.Id, cancellationToken);
    }

    public async Task<NewsResponse> UpdateAsync(int id, NewsRequest request, CancellationToken cancellationToken)
    {
        var news = await context.News.SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException(NewsMessages.NotFound);

        news.Title = request.Title;
        news.Content = request.Content;
        news.PublishedAt = ToUtc(request.PublishedAt!.Value);
        await context.SaveChangesAsync(cancellationToken);

        return await ReadResponseAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var news = await context.News.SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException(NewsMessages.NotFound);

        var imagePath = news.ImagePath;
        context.News.Remove(news);
        await context.SaveChangesAsync(cancellationToken);

        if (imagePath is not null)
        {
            imageStorage.DeleteUploaded(imagePath);
        }

        logger.LogInformation("News item {NewsId} deleted by user {UserId}", id, currentUser.UserId);
    }

    public async Task<NewsResponse> SetImageAsync(int id, IFormFile file, CancellationToken cancellationToken)
    {
        var news = await context.News.SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException(NewsMessages.NotFound);

        var oldPath = news.ImagePath;
        var newPath = await imageStorage.SaveAsync(file, ImageConstants.NewsFolder, cancellationToken);
        news.ImagePath = newPath;
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // The database still points at the old image, so the file just written would stay behind unused.
            imageStorage.DeleteUploaded(newPath);
            throw;
        }

        if (oldPath is not null)
        {
            imageStorage.DeleteUploaded(oldPath);
        }

        return await ReadResponseAsync(id, cancellationToken);
    }

    public async Task<StoredImage> GetImageAsync(int id, CancellationToken cancellationToken)
    {
        var item = await Visible(DateTime.UtcNow)
            .AsNoTracking()
            .Where(news => news.Id == id)
            .Select(news => new { news.ImagePath })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(NewsMessages.NotFound);

        if (item.ImagePath is null)
        {
            throw new NotFoundException(NewsMessages.NoImage);
        }

        return await imageStorage.OpenAsync(item.ImagePath, cancellationToken)
            ?? throw new NotFoundException(NewsMessages.NoImage);
    }

    private async Task<NewsResponse> ReadResponseAsync(int id, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var row = await Visible(now)
            .AsNoTracking()
            .Where(news => news.Id == id)
            .ToDetailsRows()
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(NewsMessages.NotFound);

        return NewsMappings.ToResponse(row, now);
    }

    // A value read as Local or with an offset becomes UTC; an unspecified one is taken as UTC already.
    internal static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Local => value.ToUniversalTime(),
        DateTimeKind.Utc => value,
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
    };
}
