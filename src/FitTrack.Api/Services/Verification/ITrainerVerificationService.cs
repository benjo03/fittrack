using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Verification;

namespace FitTrack.Api.Services.Verification;

public interface ITrainerVerificationService
{
    Task<PagedResult<TrainerVerificationResponse>> ListAsync(
        PagedRequest paging,
        TrainerVerificationFilter filter,
        CancellationToken cancellationToken);

    Task<TrainerVerificationResponse> GetAsync(int id, CancellationToken cancellationToken);

    Task<TrainerVerificationResponse> VerifyAsync(int id, CancellationToken cancellationToken);

    Task<TrainerVerificationResponse> RejectAsync(int id, RejectTrainerRequest request, CancellationToken cancellationToken);
}
