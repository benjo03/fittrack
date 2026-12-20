using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Plans;

namespace FitTrack.Api.Services.Plans;

public interface IPlanCatalogService
{
    Task<PagedResult<CatalogPlanResponse>> ListAsync(PagedRequest paging, CatalogFilter filter, CancellationToken cancellationToken);
}
