using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Plans;

namespace FitTrack.Api.Services.Plans;

public interface IPlanService
{
    Task<PagedResult<PlanListItemResponse>> ListMineAsync(PagedRequest paging, PlanFilter filter, CancellationToken cancellationToken);

    Task<PlanResponse> GetAsync(int id, CancellationToken cancellationToken);

    Task<PlanResponse> CreateAsync(PlanRequest request, CancellationToken cancellationToken);

    Task<PlanResponse> UpdateAsync(int id, PlanRequest request, CancellationToken cancellationToken);

    Task<PlanResponse> PublishAsync(int id, CancellationToken cancellationToken);

    Task<PlanResponse> UnpublishAsync(int id, CancellationToken cancellationToken);

    Task DeleteAsync(int id, CancellationToken cancellationToken);
}
