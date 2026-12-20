using FitTrack.Api.Dtos.Plans;

namespace FitTrack.Api.Services.Plans;

public interface ITrainerProfileService
{
    Task<TrainerProfileResponse> GetAsync(int trainerId, CancellationToken cancellationToken);
}
