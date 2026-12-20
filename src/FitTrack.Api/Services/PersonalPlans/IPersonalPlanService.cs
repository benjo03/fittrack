using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.PersonalPlans;

namespace FitTrack.Api.Services.PersonalPlans;

public interface IPersonalPlanService
{
    Task<PagedResult<PersonalPlanListItemResponse>> ListAsync(PagedRequest paging, PersonalPlanFilter filter, CancellationToken cancellationToken);

    Task<PersonalPlanResponse> GetAsync(int id, CancellationToken cancellationToken);

    Task<PersonalPlanResponse> CreateAsync(PersonalPlanRequest request, CancellationToken cancellationToken);

    Task<PersonalPlanResponse> UpdateAsync(int id, PersonalPlanRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(int id, CancellationToken cancellationToken);
}
