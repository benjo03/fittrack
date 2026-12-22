using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Progress;

namespace FitTrack.Api.Services.Progress;

public interface IProgressService
{
    Task<WeightProgressResponse> WeightAsync(ProgressRangeRequest request, CancellationToken cancellationToken);

    Task<VolumeProgressResponse> VolumeAsync(ProgressRangeRequest request, CancellationToken cancellationToken);

    Task<PagedResult<ExerciseRecordResponse>> RecordsAsync(PagedRequest paging, CancellationToken cancellationToken);
}
