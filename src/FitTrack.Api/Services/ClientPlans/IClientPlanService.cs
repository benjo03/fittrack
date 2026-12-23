using FitTrack.Api.Dtos.ClientPlans;
using FitTrack.Api.Dtos.Common;

namespace FitTrack.Api.Services.ClientPlans;

public interface IClientPlanService
{
    Task<PagedResult<ClientPlanListItemResponse>> ListMineAsync(PagedRequest paging, ClientPlanFilter filter, CancellationToken cancellationToken);

    Task<PagedResult<ClientPlanListItemResponse>> ListRequestsAsync(PagedRequest paging, ClientPlanFilter filter, CancellationToken cancellationToken);

    Task<PagedResult<ClientPlanListItemResponse>> ListAllAsync(PagedRequest paging, ClientPlanFilter filter, CancellationToken cancellationToken);

    Task<ClientPlanDetailsResponse> GetAsync(int id, CancellationToken cancellationToken);

    Task<ClientPlanDetailsResponse> AcceptAsync(int id, CancellationToken cancellationToken);

    Task<ClientPlanDetailsResponse> RejectAsync(int id, ClientPlanReasonRequest request, CancellationToken cancellationToken);

    Task<ClientPlanDetailsResponse> CancelAsync(int id, ClientPlanReasonRequest request, CancellationToken cancellationToken);

    Task<ClientPlanDetailsResponse> CompleteAsync(int id, CancellationToken cancellationToken);

    Task<ClientPlanDetailsResponse> ReviewAsync(int id, CreateReviewRequest request, CancellationToken cancellationToken);
}
