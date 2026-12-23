using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Health;
using FitTrack.Api.Dtos.TrainerClients;

namespace FitTrack.Api.Services.TrainerClients;

public interface ITrainerClientService
{
    Task<PagedResult<TrainerClientResponse>> ListAsync(
        PagedRequest paging,
        TrainerClientFilter filter,
        CancellationToken cancellationToken);

    Task<TrainerClientResponse> GetAsync(int clientId, CancellationToken cancellationToken);

    Task<PagedResult<HealthLogResponse>> ListHealthLogsAsync(
        int clientId,
        PagedRequest paging,
        HealthLogFilter filter,
        CancellationToken cancellationToken);
}
