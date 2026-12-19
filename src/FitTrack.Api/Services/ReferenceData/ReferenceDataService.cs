using System.Globalization;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.ReferenceData;
using FitTrack.Api.Entities;
using FitTrack.Api.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace FitTrack.Api.Services.ReferenceData;

// Shared CRUD for the lookup tables. A subclass only says how many records use an item and which texts to show.
public abstract class ReferenceDataService<TEntity>(FitTrackDbContext context, IMemoryCache cache) : IReferenceDataService
    where TEntity : class, IReferenceData, new()
{
    private static readonly string CacheKey = ReferenceDataConstants.CacheKeyPrefix + typeof(TEntity).Name;

    protected FitTrackDbContext Context => context;

    protected abstract ReferenceDataTexts Texts { get; }

    // Item id -> number of records that use it, for the given items, in one grouped query. Items without usage may be missing.
    protected abstract Task<Dictionary<int, int>> CountUsagesAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken);

    public async Task<PagedResult<ReferenceDataResponse>> ListAsync(
        PagedRequest paging,
        string? search,
        CancellationToken cancellationToken)
    {
        var query = context.Set<TEntity>().AsNoTracking();
        var term = search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            query = query.Where(item => item.Name.Contains(term));
        }

        // Newest first, so a new item appears on top of the list without a refresh.
        var page = await query
            .OrderByDescending(item => item.Id)
            .Select(item => new ReferenceDataOption(item.Id, item.Name))
            .ToPagedResultAsync(paging, cancellationToken);

        var usages = await CountUsagesAsync(page.Items.Select(item => item.Id).ToList(), cancellationToken);

        return new PagedResult<ReferenceDataResponse>
        {
            Items = page.Items
                .Select(item => new ReferenceDataResponse(item.Id, item.Name, usages.GetValueOrDefault(item.Id)))
                .ToList(),
            Page = page.Page,
            PageSize = page.PageSize,
            TotalCount = page.TotalCount,
        };
    }

    // Not paged on purpose: these tables hold a few dozen rows and feed dropdowns, which need every item.
    // The result is cached, because dropdowns read it on every screen that opens a form.
    public async Task<IReadOnlyList<ReferenceDataOption>> ListAllAsync(CancellationToken cancellationToken) =>
        (await cache.GetOrCreateAsync(CacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(ReferenceDataConstants.CacheMinutes);
            return (IReadOnlyList<ReferenceDataOption>)await context.Set<TEntity>()
                .AsNoTracking()
                .OrderBy(item => item.Name)
                .Select(item => new ReferenceDataOption(item.Id, item.Name))
                .ToListAsync(cancellationToken);
        }))!;

    public async Task<ReferenceDataResponse> GetAsync(int id, CancellationToken cancellationToken)
    {
        var item = await context.Set<TEntity>().AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException(Texts.NotFound);

        return new ReferenceDataResponse(item.Id, item.Name, await CountUsageAsync(item.Id, cancellationToken));
    }

    public async Task<ReferenceDataResponse> CreateAsync(ReferenceDataRequest request, CancellationToken cancellationToken)
    {
        await EnsureNameFreeAsync(request.Name, null, cancellationToken);

        var item = new TEntity { Name = request.Name };
        context.Set<TEntity>().Add(item);
        await SaveAsync(request.Name, null, cancellationToken);

        return new ReferenceDataResponse(item.Id, item.Name, 0);
    }

    public async Task<ReferenceDataResponse> UpdateAsync(int id, ReferenceDataRequest request, CancellationToken cancellationToken)
    {
        var item = await context.Set<TEntity>().SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException(Texts.NotFound);

        await EnsureNameFreeAsync(request.Name, id, cancellationToken);

        item.Name = request.Name;
        await SaveAsync(request.Name, id, cancellationToken);

        return new ReferenceDataResponse(item.Id, item.Name, await CountUsageAsync(id, cancellationToken));
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var item = await context.Set<TEntity>().SingleOrDefaultAsync(x => x.Id == id, cancellationToken)
            ?? throw new NotFoundException(Texts.NotFound);

        await EnsureNotInUseAsync(id, cancellationToken);

        context.Set<TEntity>().Remove(item);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A record can start using the item between the check and the delete. The foreign key then
            // rejects the delete, and the user must see the same message as for the check.
            context.ChangeTracker.Clear();
            await EnsureNotInUseAsync(id, cancellationToken);
            throw;
        }

        cache.Remove(CacheKey);
    }

    private async Task<int> CountUsageAsync(int id, CancellationToken cancellationToken) =>
        (await CountUsagesAsync([id], cancellationToken)).GetValueOrDefault(id);

    private async Task EnsureNotInUseAsync(int id, CancellationToken cancellationToken)
    {
        var usage = await CountUsageAsync(id, cancellationToken);
        if (usage > 0)
        {
            throw new ConflictException(string.Format(CultureInfo.InvariantCulture, Texts.InUseFormat, usage));
        }
    }

    // Names are unique regardless of letter case. The database collation is case-insensitive too,
    // but checking here gives the field message instead of a database error.
    private async Task EnsureNameFreeAsync(string name, int? ownId, CancellationToken cancellationToken)
    {
        var lowered = name.ToLower(CultureInfo.CurrentCulture);
        var taken = await context.Set<TEntity>()
            .AnyAsync(item => (ownId == null || item.Id != ownId) && item.Name.ToLower() == lowered, cancellationToken);

        if (taken)
        {
            throw new ConflictException(
                Texts.Duplicate,
                new Dictionary<string, string[]> { [ReferenceDataConstants.NameField] = [Texts.Duplicate] });
        }
    }

    private async Task SaveAsync(string name, int? ownId, CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two requests with the same new name can pass the check together. The unique index stops the second one.
            context.ChangeTracker.Clear();
            await EnsureNameFreeAsync(name, ownId, cancellationToken);
            throw;
        }

        cache.Remove(CacheKey);
    }
}
