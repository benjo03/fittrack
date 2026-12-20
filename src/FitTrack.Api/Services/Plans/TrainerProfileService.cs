using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Plans;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Plans;

// Only a trainer who is active and verified has a profile; for any other id the answer is the same 404.
public sealed class TrainerProfileService(FitTrackDbContext context) : ITrainerProfileService
{
    public async Task<TrainerProfileResponse> GetAsync(int trainerId, CancellationToken cancellationToken)
    {
        var trainer = await context.Users
            .AsNoTracking()
            .Where(user => user.Id == trainerId
                && user.IsActive
                && user.Role.Name == AppRoles.Trainer
                && context.TrainerVerifications.Any(verification =>
                    verification.TrainerId == user.Id && verification.Status == TrainerVerificationStatus.Verified))
            .Select(user => new { user.FirstName, user.LastName, user.Bio })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(PlanMessages.TrainerNotFound);

        var rating = await context.Reviews
            .Where(review => review.ClientPlan.Plan.TrainerId == trainerId)
            .GroupBy(review => review.ClientPlan.Plan.TrainerId)
            .Select(group => new { Average = group.Average(review => (double)review.Rating), Count = group.Count() })
            .SingleOrDefaultAsync(cancellationToken);

        var publishedPlans = await context.Plans.CountAsync(
            plan => plan.TrainerId == trainerId && plan.IsTemplate && plan.IsPublished && !plan.IsDeleted,
            cancellationToken);

        return new TrainerProfileResponse(
            $"{trainer.FirstName} {trainer.LastName}",
            trainer.Bio,
            rating is null ? null : PlanMappings.RoundRating(rating.Average),
            rating?.Count ?? 0,
            publishedPlans);
    }
}
