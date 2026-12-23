using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.ClientPlans;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Plans;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.ClientPlans;

// The trainer's edit of a client's personal copy. The catalog plan is never loaded here, so it cannot change.
// Items are changed in place by their id, so logged workouts keep pointing at their plan exercises.
public sealed class ClientPlanContentService(
    FitTrackDbContext context,
    ICurrentUserService currentUser,
    IVerifiedTrainerGuard guard,
    PlanContentSynchronizer content,
    ILogger<ClientPlanContentService> logger) : IClientPlanContentService
{
    public async Task<ClientPlanContentResponse> GetAsync(int clientPlanId, CancellationToken cancellationToken)
    {
        var target = await FindEditableAsync(clientPlanId, cancellationToken);
        return await ReadAsync(target, cancellationToken);
    }

    public async Task<ClientPlanContentResponse> UpdateAsync(
        int clientPlanId,
        ClientPlanContentRequest request,
        CancellationToken cancellationToken)
    {
        var trainerId = currentUser.UserId;
        var target = await FindEditableAsync(clientPlanId, cancellationToken);
        await guard.EnsureVerifiedAsync(trainerId, cancellationToken);
        await content.EnsureExercisesAvailableAsync(request.Workouts, trainerId, cancellationToken);

        var plan = await context.Plans
            .AsSplitQuery()
            .Include(item => item.Workouts).ThenInclude(workout => workout.Exercises).ThenInclude(exercise => exercise.Sets)
            .SingleAsync(item => item.Id == target.PlanId, cancellationToken);
        await content.SyncWorkoutsAsync(plan, request.Workouts, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Trainer {TrainerId} changed the plan of purchase {ClientPlanId}", trainerId, clientPlanId);
        return await ReadAsync(target, cancellationToken);
    }

    // Another trainer's purchase does not exist for the caller.
    private async Task<EditablePlan> FindEditableAsync(int clientPlanId, CancellationToken cancellationToken)
    {
        var trainerId = currentUser.UserId;
        var row = await context.ClientPlans
            .AsNoTracking()
            .Where(item => item.Id == clientPlanId && item.Plan.TrainerId == trainerId)
            .Select(item => new
            {
                item.Status,
                item.PersonalPlanId,
                PlanName = item.Plan.Name,
                ClientName = item.Client.FirstName + " " + item.Client.LastName,
            })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(ClientPlanMessages.NotFound);

        if (row.Status != ClientPlanStatus.Confirmed || row.PersonalPlanId is not { } planId)
        {
            throw new ConflictException(TrainerClientMessages.PlanNotEditable);
        }

        return new EditablePlan(planId, row.PlanName, row.ClientName);
    }

    private async Task<ClientPlanContentResponse> ReadAsync(EditablePlan target, CancellationToken cancellationToken)
    {
        var workouts = await context.PlanWorkouts
            .AsNoTracking()
            .AsSplitQuery()
            .Where(workout => workout.PlanId == target.PlanId)
            .Include(workout => workout.Exercises).ThenInclude(exercise => exercise.Sets)
            .Include(workout => workout.Exercises).ThenInclude(exercise => exercise.Exercise).ThenInclude(item => item.MuscleGroup)
            .ToListAsync(cancellationToken);

        return new ClientPlanContentResponse(
            target.PlanName,
            target.ClientName,
            PlanMappings.ToFullWorkouts(new Plan { Workouts = workouts }));
    }

    private sealed record EditablePlan(int PlanId, string PlanName, string ClientName);
}
