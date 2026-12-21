using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Health;

namespace FitTrack.Api.Services.Health;

public interface IGoalService
{
    // Null when the user has not chosen a goal yet.
    Task<GoalResponse?> GetCurrentAsync(CancellationToken cancellationToken);

    Task<PagedResult<GoalResponse>> HistoryAsync(PagedRequest paging, CancellationToken cancellationToken);

    Task<GoalResponse> SetCurrentAsync(SetGoalRequest request, CancellationToken cancellationToken);
}
