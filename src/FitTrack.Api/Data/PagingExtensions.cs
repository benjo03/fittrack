using FitTrack.Api.Dtos.Common;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Data;

public static class PagingExtensions
{
    // The query must already be ordered, otherwise the pages are not stable.
    // Two database round trips: one count and one page of items.
    public static async Task<PagedResult<T>> ToPagedResultAsync<T>(
        this IQueryable<T> query,
        PagedRequest request,
        CancellationToken cancellationToken = default)
    {
        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query.Skip(request.Skip).Take(request.PageSize).ToListAsync(cancellationToken);

        return new PagedResult<T>
        {
            Items = items,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalCount = totalCount,
        };
    }
}
