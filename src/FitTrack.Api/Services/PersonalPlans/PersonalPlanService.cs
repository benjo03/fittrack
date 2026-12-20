using System.Data;
using System.Globalization;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.PersonalPlans;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Plans;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.PersonalPlans;

// A client's own plans. The owner is always the user of the token; a plan of anyone else, a trainer plan and a
// deleted plan do not exist for the caller (404). Own plans are never templates, never published and cost nothing.
public sealed class PersonalPlanService(
    FitTrackDbContext context,
    ICurrentUserService currentUser,
    PlanContentSynchronizer content,
    ILogger<PersonalPlanService> logger) : IPersonalPlanService
{
    private const int SqlDeadlockVictim = 1205;

    public async Task<PagedResult<PersonalPlanListItemResponse>> ListAsync(
        PagedRequest paging,
        PersonalPlanFilter filter,
        CancellationToken cancellationToken)
    {
        var query = OwnPlans().AsNoTracking();

        var term = filter.Search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            query = query.Where(plan => plan.Name.Contains(term));
        }

        // Newest first, so a new plan appears on top of the list without a refresh.
        return await query
            .OrderByDescending(plan => plan.Id)
            .Select(plan => new PersonalPlanListItemResponse(
                plan.Id,
                plan.Name,
                plan.SplitType.Name,
                plan.Workouts.Count,
                plan.CreatedAt))
            .ToPagedResultAsync(paging, cancellationToken);
    }

    public async Task<PersonalPlanResponse> GetAsync(int id, CancellationToken cancellationToken)
    {
        var plan = await OwnPlans()
            .AsNoTracking()
            .AsSplitQuery()
            .Include(item => item.SplitType)
            .Include(item => item.Workouts).ThenInclude(workout => workout.Exercises).ThenInclude(exercise => exercise.Sets)
            .Include(item => item.Workouts).ThenInclude(workout => workout.Exercises).ThenInclude(exercise => exercise.Exercise).ThenInclude(item => item.MuscleGroup)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException(PersonalPlanMessages.NotFound);

        return PlanMappings.ToPersonalResponse(plan);
    }

    public async Task<PersonalPlanResponse> CreateAsync(PersonalPlanRequest request, CancellationToken cancellationToken)
    {
        var ownerId = currentUser.UserId;
        await content.EnsureSplitTypeExistsAsync(request.SplitTypeId, cancellationToken);
        await content.EnsureExercisesAvailableAsync(request.Workouts, ownerId, cancellationToken);

        var plan = new Plan
        {
            OwnerClientId = ownerId,
            Name = request.Name,
            Description = request.Description,
            SplitTypeId = request.SplitTypeId,
            IsTemplate = false,
            CreatedAt = DateTime.UtcNow,
        };
        content.AddWorkouts(plan, request.Workouts);

        // The count and the insert run in one serializable transaction: two creates that arrive together lock the
        // same range of this owner's plans, so one of them waits or is chosen as a deadlock victim and nobody
        // can pass the limit.
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            var count = await OwnPlans().CountAsync(cancellationToken);
            if (count >= PlanLimits.MaxPersonalPlans)
            {
                throw new BusinessException(
                    string.Format(CultureInfo.InvariantCulture, PersonalPlanMessages.LimitReachedFormat, PlanLimits.MaxPersonalPlans));
            }

            context.Plans.Add(plan);
            await context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch (Exception exception) when (IsDeadlock(exception))
        {
            logger.LogWarning(exception, "A create of an own plan of user {UserId} was chosen as a deadlock victim", ownerId);
            throw new ConflictException(PersonalPlanMessages.TryAgain);
        }

        logger.LogInformation("Client {ClientId} created own plan {PlanId}", ownerId, plan.Id);
        return await GetAsync(plan.Id, cancellationToken);
    }

    // Items with an id are changed in place, so rows other tables point at keep their id.
    public async Task<PersonalPlanResponse> UpdateAsync(int id, PersonalPlanRequest request, CancellationToken cancellationToken)
    {
        var plan = await OwnPlans()
            .AsSplitQuery()
            .Include(item => item.Workouts).ThenInclude(workout => workout.Exercises).ThenInclude(exercise => exercise.Sets)
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException(PersonalPlanMessages.NotFound);

        await content.EnsureSplitTypeExistsAsync(request.SplitTypeId, cancellationToken);
        await content.EnsureExercisesAvailableAsync(request.Workouts, currentUser.UserId, cancellationToken);

        plan.Name = request.Name;
        plan.Description = request.Description;
        plan.SplitTypeId = request.SplitTypeId;

        await content.SyncWorkoutsAsync(plan, request.Workouts, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Client {ClientId} updated own plan {PlanId}", currentUser.UserId, plan.Id);
        return await GetAsync(id, cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var plan = await OwnPlans().SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new NotFoundException(PersonalPlanMessages.NotFound);

        var inProgress = await context.WorkoutLogs
            .Where(log => log.Status == WorkoutLogStatus.InProgress
                && log.PlanWorkoutId != null
                && log.PlanWorkout!.PlanId == id)
            .Select(log => log.PlanWorkout!.Name)
            .FirstOrDefaultAsync(cancellationToken);
        if (inProgress is not null)
        {
            throw new ConflictException(string.Format(CultureInfo.InvariantCulture, PersonalPlanMessages.InProgressFormat, inProgress));
        }

        // Soft delete: finished workouts keep pointing at the plan. A deleted plan frees its slot of the limit.
        plan.IsDeleted = true;
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Client {ClientId} deleted own plan {PlanId}", currentUser.UserId, plan.Id);
    }

    private IQueryable<Plan> OwnPlans()
    {
        var ownerId = currentUser.UserId;
        return context.Plans.Where(plan => plan.OwnerClientId == ownerId && !plan.IsDeleted);
    }

    private static bool IsDeadlock(Exception exception) =>
        exception is SqlException { Number: SqlDeadlockVictim }
        || exception.InnerException is SqlException { Number: SqlDeadlockVictim };
}
