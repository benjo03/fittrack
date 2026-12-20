namespace FitTrack.Api.Services.Plans;

// The one place that decides whether a trainer may create, change or publish plans.
public interface IVerifiedTrainerGuard
{
    // Throws ForbiddenException with a clear message when the trainer is not verified.
    Task EnsureVerifiedAsync(int trainerId, CancellationToken cancellationToken);
}
