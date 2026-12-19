using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace FitTrack.Api.Services.ReferenceData;

public sealed class SplitTypeService(FitTrackDbContext context, IMemoryCache cache)
    : ReferenceDataService<Entities.SplitType>(context, cache), ISplitTypeService
{
    protected override ReferenceDataTexts Texts => ReferenceDataMessages.SplitType;

    // Soft-deleted plans count too: their rows still hold the foreign key.
    protected override async Task<Dictionary<int, int>> CountUsagesAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken) =>
        await Context.Plans
            .Where(plan => ids.Contains(plan.SplitTypeId))
            .GroupBy(plan => plan.SplitTypeId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Key, group => group.Count, cancellationToken);
}
