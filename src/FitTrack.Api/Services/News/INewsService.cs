using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.News;
using FitTrack.Api.Services.Files;

namespace FitTrack.Api.Services.News;

public interface INewsService
{
    // Newest first. Everyone except an Admin sees only items whose publish time has passed.
    Task<PagedResult<NewsListItemResponse>> ListAsync(PagedRequest paging, NewsFilter filter, CancellationToken cancellationToken);

    Task<NewsResponse> GetAsync(int id, CancellationToken cancellationToken);

    Task<NewsResponse> CreateAsync(NewsRequest request, CancellationToken cancellationToken);

    Task<NewsResponse> UpdateAsync(int id, NewsRequest request, CancellationToken cancellationToken);

    // Hard delete: nothing references a news item. The image file goes with it.
    Task DeleteAsync(int id, CancellationToken cancellationToken);

    Task<NewsResponse> SetImageAsync(int id, IFormFile file, CancellationToken cancellationToken);

    Task<StoredImage> GetImageAsync(int id, CancellationToken cancellationToken);
}
