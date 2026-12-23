using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Health;
using FitTrack.Api.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Health;

// The health log of one user, newest day first. The caller decides whose log may be read.
public static class HealthLogQueries
{
    public static async Task<PagedResult<HealthLogResponse>> PageAsync(
        FitTrackDbContext context,
        int userId,
        PagedRequest paging,
        HealthLogFilter filter,
        CancellationToken cancellationToken)
    {
        if (filter is { From: { } from, To: { } to } && to < from)
        {
            throw new BusinessException(
                HealthLogMessages.HistoryRange,
                new Dictionary<string, string[]> { [HealthLogMessages.HistoryToField] = [HealthLogMessages.HistoryRange] });
        }

        var query = context.HealthLogs.AsNoTracking().Where(log => log.UserId == userId);
        if (filter.From is { } lower)
        {
            query = query.Where(log => log.Date >= lower);
        }

        if (filter.To is { } upper)
        {
            query = query.Where(log => log.Date <= upper);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(log => log.Date)
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .Select(log => new HealthLogResponse(log.Id, log.Date, log.WeightKg, log.CaloriesKcal))
            .ToListAsync(cancellationToken);

        return new PagedResult<HealthLogResponse>
        {
            Items = items,
            Page = paging.Page,
            PageSize = paging.PageSize,
            TotalCount = totalCount,
        };
    }
}
