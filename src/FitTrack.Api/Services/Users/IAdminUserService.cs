using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Users;

namespace FitTrack.Api.Services.Users;

public interface IAdminUserService
{
    Task<PagedResult<AdminUserResponse>> ListAsync(PagedRequest paging, AdminUserFilter filter, CancellationToken cancellationToken);

    Task<AdminUserResponse> GetAsync(int id, CancellationToken cancellationToken);

    Task<AdminUserResponse> UpdateAsync(int id, AdminUpdateUserRequest request, CancellationToken cancellationToken);

    Task ChangePasswordAsync(int id, AdminChangePasswordRequest request, CancellationToken cancellationToken);

    Task<AdminUserResponse> SetActiveAsync(int id, bool isActive, CancellationToken cancellationToken);
}
