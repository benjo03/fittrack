using FitTrack.Api.Constants;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;

namespace FitTrack.Api.Services.Verification;

// The only place that says which status changes are allowed.
public static class TrainerVerificationTransitions
{
    public static bool IsAllowed(TrainerVerificationStatus from, TrainerVerificationStatus to) =>
        from == TrainerVerificationStatus.Pending
        && to is TrainerVerificationStatus.Verified or TrainerVerificationStatus.Rejected;

    public static void EnsureAllowed(TrainerVerificationStatus from, TrainerVerificationStatus to)
    {
        if (!IsAllowed(from, to))
        {
            throw new BusinessException(AdminMessages.VerificationNotPending(from));
        }
    }
}
