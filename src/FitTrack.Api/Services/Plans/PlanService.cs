using System.Globalization;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Plans;
using FitTrack.Api.Entities;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.CurrentUser;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Plans;

// Plans of trainers. The trainer is always the user of the token. Only catalog plans (IsTemplate) are handled
// here; the personal copy a client gets after a purchase is created in step 3.5.
public sealed class PlanService(
    FitTrackDbContext context,
    ICurrentUserService currentUser,
    IVerifiedTrainerGuard guard,
    PlanContentSynchronizer content,
    ILogger<PlanService> logger) : IPlanService
{
    public async Task<PagedResult<PlanListItemResponse>> ListMineAsync(
        PagedRequest paging,
        PlanFilter filter,
        CancellationToken cancellationToken)
    {
        var trainerId = currentUser.UserId;
        var query = context.Plans.AsNoTracking().Where(plan => plan.TrainerId == trainerId && plan.IsTemplate && !plan.IsDeleted);

        var term = filter.Search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            query = query.Where(plan => plan.Name.Contains(term));
        }

        if (filter.IsPublished is { } isPublished)
        {
            query = query.Where(plan => plan.IsPublished == isPublished);
        }

        // Newest first, so a new plan appears on top of the list without a refresh.
        var page = await query
            .OrderByDescending(plan => plan.Id)
            .Select(plan => new PlanListRow(
                plan.Id,
                plan.Name,
                plan.SplitType.Name,
                plan.DurationWeeks!.Value,
                plan.Price,
                plan.IsPublished,
                plan.Workouts.Count,
                plan.CreatedAt))
            .ToPagedResultAsync(paging, cancellationToken);

        var ids = page.Items.Select(row => row.Id).ToList();
        var active = await PlanQueries.ActiveClientCountsAsync(context, ids, cancellationToken);
        var ratings = await PlanQueries.RatingsAsync(context, ids, cancellationToken);

        return new PagedResult<PlanListItemResponse>
        {
            Items = page.Items
                .Select(row => new PlanListItemResponse(
                    row.Id,
                    row.Name,
                    row.SplitTypeName,
                    row.DurationWeeks,
                    row.Price,
                    ImageUrl: null,
                    row.IsPublished,
                    row.WorkoutCount,
                    active.GetValueOrDefault(row.Id),
                    ratings.GetValueOrDefault(row.Id).Average,
                    ratings.GetValueOrDefault(row.Id).Count,
                    row.CreatedAt))
                .ToList(),
            Page = page.Page,
            PageSize = page.PageSize,
            TotalCount = page.TotalCount,
        };
    }

    // The owner and the admin get the full tree. Anyone else sees a preview of a published plan of an active
    // trainer; every other plan does not exist for them.
    public async Task<PlanResponse> GetAsync(int id, CancellationToken cancellationToken)
    {
        var header = await context.Plans
            .AsNoTracking()
            .Where(plan => plan.Id == id && plan.IsTemplate && !plan.IsDeleted)
            .Select(plan => new { plan.TrainerId, plan.IsPublished, TrainerIsActive = plan.Trainer!.IsActive })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(PlanMessages.NotFound);

        var full = header.TrainerId == currentUser.UserId || currentUser.IsInRole(AppRoles.Admin);
        if (!full && !(header.IsPublished && header.TrainerIsActive))
        {
            throw new NotFoundException(PlanMessages.NotFound);
        }

        return await ReadResponseAsync(id, full, cancellationToken);
    }

    public async Task<PlanResponse> CreateAsync(PlanRequest request, CancellationToken cancellationToken)
    {
        var trainerId = currentUser.UserId;
        await guard.EnsureVerifiedAsync(trainerId, cancellationToken);
        await content.EnsureSplitTypeExistsAsync(request.SplitTypeId, cancellationToken);
        await content.EnsureExercisesAvailableAsync(request.Workouts, trainerId, cancellationToken);

        // One SaveChanges makes the whole tree all or nothing.
        var plan = new Plan
        {
            TrainerId = trainerId,
            Name = request.Name,
            Description = request.Description,
            SplitTypeId = request.SplitTypeId,
            DurationWeeks = request.DurationWeeks,
            Price = request.Price,
            IsTemplate = true,
            CreatedAt = DateTime.UtcNow,
        };

        content.AddWorkouts(plan, request.Workouts);

        context.Plans.Add(plan);
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Trainer {TrainerId} created plan {PlanId}", trainerId, plan.Id);
        return await ReadResponseAsync(plan.Id, full: true, cancellationToken);
    }

    // Items with an id are changed in place, so rows other tables point at keep their id.
    public async Task<PlanResponse> UpdateAsync(int id, PlanRequest request, CancellationToken cancellationToken)
    {
        var trainerId = currentUser.UserId;
        var plan = await context.Plans
            .AsSplitQuery()
            .Include(item => item.Workouts)
            .ThenInclude(workout => workout.Exercises)
            .ThenInclude(exercise => exercise.Sets)
            .SingleOrDefaultAsync(item => item.Id == id && item.IsTemplate && !item.IsDeleted, cancellationToken)
            ?? throw new NotFoundException(PlanMessages.NotFound);

        EnsureOwner(plan, trainerId);
        await guard.EnsureVerifiedAsync(trainerId, cancellationToken);
        await content.EnsureSplitTypeExistsAsync(request.SplitTypeId, cancellationToken);
        await content.EnsureExercisesAvailableAsync(request.Workouts, trainerId, cancellationToken);

        plan.Name = request.Name;
        plan.Description = request.Description;
        plan.SplitTypeId = request.SplitTypeId;
        plan.DurationWeeks = request.DurationWeeks;
        plan.Price = request.Price;

        await content.SyncWorkoutsAsync(plan, request.Workouts, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Trainer {TrainerId} updated plan {PlanId}", trainerId, plan.Id);
        return await ReadResponseAsync(id, full: true, cancellationToken);
    }

    public async Task<PlanResponse> PublishAsync(int id, CancellationToken cancellationToken)
    {
        var plan = await FindOwnedAsync(id, cancellationToken);
        await guard.EnsureVerifiedAsync(plan.TrainerId!.Value, cancellationToken);

        plan.IsPublished = true;
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Trainer {TrainerId} published plan {PlanId}", plan.TrainerId, plan.Id);
        return await ReadResponseAsync(id, full: true, cancellationToken);
    }

    public async Task<PlanResponse> UnpublishAsync(int id, CancellationToken cancellationToken)
    {
        var plan = await FindOwnedAsync(id, cancellationToken);

        plan.IsPublished = false;
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Trainer {TrainerId} unpublished plan {PlanId}", plan.TrainerId, plan.Id);
        return await ReadResponseAsync(id, full: true, cancellationToken);
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        var plan = await FindOwnedAsync(id, cancellationToken);

        var active = (await PlanQueries.ActiveClientCountsAsync(context, [id], cancellationToken)).GetValueOrDefault(id);
        if (active > 0)
        {
            throw new ConflictException(string.Format(CultureInfo.InvariantCulture, PlanMessages.InUseFormat, active));
        }

        // Soft delete: finished purchases and their reviews keep pointing at the plan.
        plan.IsDeleted = true;
        plan.IsPublished = false;
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Trainer {TrainerId} deleted plan {PlanId}", plan.TrainerId, plan.Id);
    }

    private async Task<PlanResponse> ReadResponseAsync(int id, bool full, CancellationToken cancellationToken)
    {
        var plan = await context.Plans
            .AsNoTracking()
            .Include(item => item.Trainer)
            .Include(item => item.SplitType)
            .SingleAsync(item => item.Id == id, cancellationToken);
        var rating = (await PlanQueries.RatingsAsync(context, [id], cancellationToken)).GetValueOrDefault(id);
        var isPaid = (await PlanQueries.PaidPlanIdsAsync(context, currentUser.UserId, [id], cancellationToken)).Contains(id);

        if (!full)
        {
            var previews = await context.PlanWorkouts
                .AsNoTracking()
                .Where(workout => workout.PlanId == id)
                .OrderBy(workout => workout.Order)
                .ThenBy(workout => workout.Id)
                .Select(workout => new
                {
                    workout.Id,
                    workout.Name,
                    workout.Order,
                    Exercises = workout.Exercises
                        .OrderBy(exercise => exercise.Order)
                        .ThenBy(exercise => exercise.Id)
                        .Select(exercise => new
                        {
                            exercise.Id,
                            exercise.ExerciseId,
                            exercise.Exercise.Name,
                            MuscleGroupName = exercise.Exercise.MuscleGroup.Name,
                            exercise.Exercise.ImagePath,
                            exercise.Order,
                        })
                        .ToList(),
                })
                .ToListAsync(cancellationToken);

            return PlanMappings.ToPreviewResponse(
                plan,
                rating,
                isPaid,
                previews
                    .Select(workout => PlanMappings.ToPreviewWorkout(
                        workout.Id,
                        workout.Name,
                        workout.Order,
                        workout.Exercises
                            .Select(exercise => PlanMappings.ToPreviewExercise(
                                exercise.Id, exercise.ExerciseId, exercise.Name, exercise.MuscleGroupName, exercise.ImagePath, exercise.Order))
                            .ToList()))
                    .ToList());
        }

        plan.Workouts = await context.PlanWorkouts
            .AsNoTracking()
            .AsSplitQuery()
            .Where(workout => workout.PlanId == id)
            .Include(workout => workout.Exercises).ThenInclude(exercise => exercise.Sets)
            .Include(workout => workout.Exercises).ThenInclude(exercise => exercise.Exercise).ThenInclude(item => item.MuscleGroup)
            .ToListAsync(cancellationToken);
        var active = (await PlanQueries.ActiveClientCountsAsync(context, [id], cancellationToken)).GetValueOrDefault(id);

        return PlanMappings.ToFullResponse(plan, rating, active, isPaid);
    }

    private async Task<Plan> FindOwnedAsync(int id, CancellationToken cancellationToken)
    {
        var plan = await context.Plans
            .SingleOrDefaultAsync(item => item.Id == id && item.IsTemplate && !item.IsDeleted, cancellationToken)
            ?? throw new NotFoundException(PlanMessages.NotFound);

        EnsureOwner(plan, currentUser.UserId);
        return plan;
    }

    private static void EnsureOwner(Plan plan, int userId)
    {
        if (plan.TrainerId != userId)
        {
            throw new ForbiddenException(PlanMessages.NotOwner);
        }
    }

    private sealed record PlanListRow(
        int Id,
        string Name,
        string SplitTypeName,
        int DurationWeeks,
        decimal Price,
        bool IsPublished,
        int WorkoutCount,
        DateTime CreatedAt);
}
