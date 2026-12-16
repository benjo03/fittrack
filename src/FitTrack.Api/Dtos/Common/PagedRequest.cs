using FitTrack.Api.Constants;

namespace FitTrack.Api.Dtos.Common;

// Query parameters of every list endpoint. Out-of-range values are corrected, never rejected,
// so a client asking for pageSize=1000 receives at most PagingConstants.MaxPageSize items.
public sealed class PagedRequest
{
    private int _page = PagingConstants.DefaultPage;
    private int _pageSize = PagingConstants.DefaultPageSize;

    public int Page
    {
        get => _page;
        set => _page = value < PagingConstants.DefaultPage ? PagingConstants.DefaultPage : value;
    }

    public int PageSize
    {
        get => _pageSize;
        set => _pageSize = value < 1 ? PagingConstants.DefaultPageSize : Math.Min(value, PagingConstants.MaxPageSize);
    }

    public int Skip => (int)Math.Min((long)(Page - 1) * PageSize, int.MaxValue);
}
