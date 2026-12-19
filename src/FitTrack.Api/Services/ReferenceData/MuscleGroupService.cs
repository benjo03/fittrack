using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace FitTrack.Api.Services.ReferenceData;

public sealed class MuscleGroupService(FitTrackDbContext context, IMemoryCache cache)
    : ReferenceDataService<Entities.MuscleGroup>(context, cache), IMuscleGroupService
{
    protected override ReferenceDataTexts Texts => ReferenceDataMessages.MuscleGroup;

    // Soft-deleted exercises count too: their rows still hold the foreign key.
    protected override async Task<Dictionary<int, int>> CountUsagesAsync(IReadOnlyCollection<int> ids, CancellationToken cancellationToken) =>
        await Context.Exercises
            .Where(exercise => ids.Contains(exercise.MuscleGroupId))
            .GroupBy(exercise => exercise.MuscleGroupId)
            .Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Key, group => group.Count, cancellationToken);
}
