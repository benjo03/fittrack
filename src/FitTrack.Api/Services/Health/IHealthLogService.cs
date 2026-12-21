using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Health;

namespace FitTrack.Api.Services.Health;

public interface IHealthLogService
{
    Task<PagedResult<HealthLogResponse>> ListAsync(PagedRequest paging, HealthLogFilter filter, CancellationToken cancellationToken);

    Task<HealthLogResponse> GetAsync(int id, CancellationToken cancellationToken);

    Task<HealthLogResponse> CreateAsync(HealthLogRequest request, CancellationToken cancellationToken);

    Task<HealthLogResponse> UpdateAsync(int id, HealthLogRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(int id, CancellationToken cancellationToken);
}
