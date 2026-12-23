using FitTrack.Api.Dtos.ClientPlans;

namespace FitTrack.Api.Services.ClientPlans;

public interface IClientPlanContentService
{
    Task<ClientPlanContentResponse> GetAsync(int clientPlanId, CancellationToken cancellationToken);

    Task<ClientPlanContentResponse> UpdateAsync(
        int clientPlanId,
        ClientPlanContentRequest request,
        CancellationToken cancellationToken);
}
