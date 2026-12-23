using FitTrack.Api.Dtos.Dashboard;

namespace FitTrack.Api.Services.Dashboard;

public interface IDashboardService
{
    Task<DashboardResponse> GetAsync(DashboardRequest request, CancellationToken cancellationToken);
}
