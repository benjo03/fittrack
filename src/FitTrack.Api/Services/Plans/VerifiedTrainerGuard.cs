using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Plans;

public sealed class VerifiedTrainerGuard(FitTrackDbContext context) : IVerifiedTrainerGuard
{
    public async Task EnsureVerifiedAsync(int trainerId, CancellationToken cancellationToken)
    {
        var verified = await context.TrainerVerifications.AnyAsync(
            verification => verification.TrainerId == trainerId && verification.Status == TrainerVerificationStatus.Verified,
            cancellationToken);

        if (!verified)
        {
            throw new ForbiddenException(PlanMessages.TrainerNotVerified);
        }
    }
}
