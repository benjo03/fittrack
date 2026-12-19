using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.ReferenceData;

namespace FitTrack.Api.Services.ReferenceData;

public interface IReferenceDataService
{
    Task<PagedResult<ReferenceDataResponse>> ListAsync(PagedRequest paging, string? search, CancellationToken cancellationToken);

    Task<IReadOnlyList<ReferenceDataOption>> ListAllAsync(CancellationToken cancellationToken);

    Task<ReferenceDataResponse> GetAsync(int id, CancellationToken cancellationToken);

    Task<ReferenceDataResponse> CreateAsync(ReferenceDataRequest request, CancellationToken cancellationToken);

    Task<ReferenceDataResponse> UpdateAsync(int id, ReferenceDataRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(int id, CancellationToken cancellationToken);
}

public interface IMuscleGroupService : IReferenceDataService
{
}

public interface IEquipmentTypeService : IReferenceDataService
{
}

public interface ISplitTypeService : IReferenceDataService
{
}
