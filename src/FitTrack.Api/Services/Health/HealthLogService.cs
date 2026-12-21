using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Health;
using FitTrack.Api.Entities;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.CurrentUser;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Health;

public sealed class HealthLogService(
    FitTrackDbContext context,
    ICurrentUserService currentUser,
    ILogger<HealthLogService> logger) : IHealthLogService
{
    public async Task<PagedResult<HealthLogResponse>> ListAsync(PagedRequest paging, HealthLogFilter filter, CancellationToken cancellationToken)
    {
        if (filter is { From: { } from, To: { } to } && to < from)
        {
            throw new BusinessException(
                HealthLogMessages.HistoryRange,
                new Dictionary<string, string[]> { [HealthLogMessages.HistoryToField] = [HealthLogMessages.HistoryRange] });
        }

        var userId = currentUser.UserId;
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

    public async Task<HealthLogResponse> GetAsync(int id, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        return await context.HealthLogs
            .AsNoTracking()
            .Where(log => log.Id == id && log.UserId == userId)
            .Select(log => new HealthLogResponse(log.Id, log.Date, log.WeightKg, log.CaloriesKcal))
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(HealthLogMessages.NotFound);
    }

    public async Task<HealthLogResponse> CreateAsync(HealthLogRequest request, CancellationToken cancellationToken)
    {
        var date = Validate(request);
        var userId = currentUser.UserId;
        await EnsureDateFreeAsync(userId, date, null, cancellationToken);

        var log = new HealthLog
        {
            UserId = userId,
            Date = date,
            WeightKg = request.WeightKg,
            CaloriesKcal = request.CaloriesKcal,
        };
        context.HealthLogs.Add(log);
        await SaveAsync(userId, date, null, cancellationToken);
        logger.LogInformation("User {UserId} added health log entry {HealthLogId}", userId, log.Id);
        return ToResponse(log);
    }

    public async Task<HealthLogResponse> UpdateAsync(int id, HealthLogRequest request, CancellationToken cancellationToken)
    {
        var date = Validate(request);
        var userId = currentUser.UserId;
        var log = await context.HealthLogs.SingleOrDefaultAsync(item => item.Id == id && item.UserId == userId, cancellationToken)
            ?? throw new NotFoundException(HealthLogMessages.NotFound);
        await EnsureDateFreeAsync(userId, date, id, cancellationToken);

        log.Date = date;
        log.WeightKg = request.WeightKg;
        log.CaloriesKcal = request.CaloriesKcal;
        await SaveAsync(userId, date, id, cancellationToken);
        return ToResponse(log);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var log = await context.HealthLogs.SingleOrDefaultAsync(item => item.Id == id && item.UserId == userId, cancellationToken)
            ?? throw new NotFoundException(HealthLogMessages.NotFound);
        context.HealthLogs.Remove(log);
        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation("User {UserId} deleted health log entry {HealthLogId}", userId, id);
    }

    // The date is required by the model binding; the rest of the date and weight rules need the clock or the decimals.
    private static DateOnly Validate(HealthLogRequest request)
    {
        var date = request.Date!.Value;
        if (date > HealthLogLimits.LatestDate(DateTime.UtcNow))
        {
            throw new BusinessException(
                HealthLogMessages.DateInFuture,
                new Dictionary<string, string[]> { [HealthLogMessages.DateField] = [HealthLogMessages.DateInFuture] });
        }

        if (decimal.Round(request.WeightKg, HealthLogLimits.WeightDecimals) != request.WeightKg)
        {
            throw new BusinessException(
                HealthLogMessages.WeightDecimals,
                new Dictionary<string, string[]> { [HealthLogMessages.WeightField] = [HealthLogMessages.WeightDecimals] });
        }

        return date;
    }

    private async Task EnsureDateFreeAsync(int userId, DateOnly date, int? ownId, CancellationToken cancellationToken)
    {
        if (await context.HealthLogs.AnyAsync(log => log.UserId == userId && log.Date == date && log.Id != ownId, cancellationToken))
        {
            throw DateTaken();
        }
    }

    private async Task SaveAsync(int userId, DateOnly date, int? ownId, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A second request can take the day between the check and the save: the unique index decides.
            context.ChangeTracker.Clear();
            await EnsureDateFreeAsync(userId, date, ownId, cancellationToken);
            throw;
        }
    }

    private static ConflictException DateTaken() =>
        new(
            HealthLogMessages.DateTaken,
            new Dictionary<string, string[]> { [HealthLogMessages.DateField] = [HealthLogMessages.DateTaken] });

    private static HealthLogResponse ToResponse(HealthLog log) => new(log.Id, log.Date, log.WeightKg, log.CaloriesKcal);
}
