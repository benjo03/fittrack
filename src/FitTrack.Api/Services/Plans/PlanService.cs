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
                plan.DurationWeeks,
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
            .Select(plan => new { plan.TrainerId, plan.IsPublished, TrainerIsActive = plan.Trainer.IsActive })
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
        await EnsureSplitTypeExistsAsync(request.SplitTypeId, cancellationToken);
        await EnsureExercisesAvailableAsync(request, trainerId, cancellationToken);

        // Everything is new here, so an id in the request is refused. One SaveChanges makes the whole tree all or nothing.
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

        for (var index = 0; index < request.Workouts.Count; index++)
        {
            if (request.Workouts[index].Id is not null)
            {
                throw UnknownItem($"{PlanMessages.WorkoutsField}[{index}].id");
            }

            SyncWorkout(plan, existing: null, request.Workouts[index], index);
        }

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
        await EnsureSplitTypeExistsAsync(request.SplitTypeId, cancellationToken);
        await EnsureExercisesAvailableAsync(request, trainerId, cancellationToken);

        plan.Name = request.Name;
        plan.Description = request.Description;
        plan.SplitTypeId = request.SplitTypeId;
        plan.DurationWeeks = request.DurationWeeks;
        plan.Price = request.Price;

        await SyncWorkoutsAsync(plan, request.Workouts, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Trainer {TrainerId} updated plan {PlanId}", trainerId, plan.Id);
        return await ReadResponseAsync(id, full: true, cancellationToken);
    }

    public async Task<PlanResponse> PublishAsync(int id, CancellationToken cancellationToken)
    {
        var plan = await FindOwnedAsync(id, cancellationToken);
        await guard.EnsureVerifiedAsync(plan.TrainerId, cancellationToken);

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

    private async Task EnsureSplitTypeExistsAsync(int splitTypeId, CancellationToken cancellationToken)
    {
        if (!await context.SplitTypes.AnyAsync(item => item.Id == splitTypeId, cancellationToken))
        {
            throw new BusinessException(
                ErrorMessages.BadRequest,
                new Dictionary<string, string[]> { [PlanMessages.SplitTypeField] = [PlanMessages.SplitTypeMissing] });
        }
    }

    // Every exercise of the request must be visible to the trainer: a catalog exercise or the trainer's own custom one.
    private async Task EnsureExercisesAvailableAsync(PlanRequest request, int trainerId, CancellationToken cancellationToken)
    {
        var requested = request.Workouts.SelectMany(workout => workout.Exercises).Select(exercise => exercise.ExerciseId).Distinct().ToList();
        var available = (await context.Exercises
            .Where(exercise => requested.Contains(exercise.Id) && !exercise.IsDeleted && (!exercise.IsCustom || exercise.CreatedById == trainerId))
            .Select(exercise => exercise.Id)
            .ToListAsync(cancellationToken)).ToHashSet();

        var errors = new Dictionary<string, string[]>();
        for (var workoutIndex = 0; workoutIndex < request.Workouts.Count; workoutIndex++)
        {
            var exercises = request.Workouts[workoutIndex].Exercises;
            for (var exerciseIndex = 0; exerciseIndex < exercises.Count; exerciseIndex++)
            {
                if (!available.Contains(exercises[exerciseIndex].ExerciseId))
                {
                    errors[$"{PlanMessages.WorkoutsField}[{workoutIndex}].exercises[{exerciseIndex}].{PlanMessages.ExerciseIdField}"] =
                        [PlanMessages.ExerciseMissing];
                }
            }
        }

        if (errors.Count > 0)
        {
            throw new BusinessException(ErrorMessages.BadRequest, errors);
        }
    }

    private async Task SyncWorkoutsAsync(Plan plan, List<PlanWorkoutRequest> requests, CancellationToken cancellationToken)
    {
        var existing = plan.Workouts.ToDictionary(workout => workout.Id);
        var used = new HashSet<int>();

        for (var index = 0; index < requests.Count; index++)
        {
            var request = requests[index];
            PlanWorkout? current = null;
            if (request.Id is { } workoutId && (!existing.TryGetValue(workoutId, out current) || !used.Add(workoutId)))
            {
                throw UnknownItem($"{PlanMessages.WorkoutsField}[{index}].id");
            }

            SyncWorkout(plan, current, request, index);
        }

        var removed = plan.Workouts.Where(workout => workout.Id != 0 && !used.Contains(workout.Id)).ToList();
        if (removed.Count == 0)
        {
            return;
        }

        var removedIds = removed.Select(workout => workout.Id).ToList();
        var loggedId = await context.WorkoutLogs
            .Where(log => log.PlanWorkoutId != null && removedIds.Contains(log.PlanWorkoutId.Value))
            .Select(log => log.PlanWorkoutId)
            .FirstOrDefaultAsync(cancellationToken);

        if (loggedId is { } blockedId)
        {
            var name = removed.Single(workout => workout.Id == blockedId).Name;
            throw new ConflictException(string.Format(CultureInfo.InvariantCulture, PlanMessages.WorkoutInUseFormat, name));
        }

        context.PlanWorkouts.RemoveRange(removed);
    }

    // Writes one workout from its request. With existing == null a new workout is added, otherwise it is changed in place.
    private void SyncWorkout(Plan plan, PlanWorkout? existing, PlanWorkoutRequest request, int index)
    {
        var workout = existing ?? new PlanWorkout();
        if (existing is null)
        {
            plan.Workouts.Add(workout);
        }

        workout.Name = request.Name;
        workout.Order = index + 1;

        var currentExercises = workout.Exercises.ToDictionary(exercise => exercise.Id);
        var used = new HashSet<int>();
        for (var exerciseIndex = 0; exerciseIndex < request.Exercises.Count; exerciseIndex++)
        {
            var exerciseRequest = request.Exercises[exerciseIndex];
            var path = $"{PlanMessages.WorkoutsField}[{index}].exercises[{exerciseIndex}]";
            PlanExercise? current = null;
            if (exerciseRequest.Id is { } itemId && (!currentExercises.TryGetValue(itemId, out current) || !used.Add(itemId)))
            {
                throw UnknownItem($"{path}.id");
            }

            SyncExercise(workout, current, exerciseRequest, exerciseIndex, path);
        }

        context.PlanExercises.RemoveRange(workout.Exercises.Where(exercise => exercise.Id != 0 && !used.Contains(exercise.Id)).ToList());
    }

    private void SyncExercise(PlanWorkout workout, PlanExercise? existing, PlanExerciseRequest request, int index, string path)
    {
        var item = existing ?? new PlanExercise();
        if (existing is null)
        {
            workout.Exercises.Add(item);
        }

        item.ExerciseId = request.ExerciseId;
        item.Order = index + 1;

        var currentSets = item.Sets.ToDictionary(set => set.Id);
        var used = new HashSet<int>();
        for (var setIndex = 0; setIndex < request.Sets.Count; setIndex++)
        {
            var setRequest = request.Sets[setIndex];
            PlanExerciseSet? current = null;
            if (setRequest.Id is { } setId && (!currentSets.TryGetValue(setId, out current) || !used.Add(setId)))
            {
                throw UnknownItem($"{path}.sets[{setIndex}].id");
            }

            var set = current ?? new PlanExerciseSet();
            if (current is null)
            {
                item.Sets.Add(set);
            }

            set.Order = setIndex + 1;
            set.SetType = setRequest.SetType;
            set.TargetReps = setRequest.TargetReps;
            set.TargetRepsMax = setRequest.TargetRepsMax;
            set.TargetRir = setRequest.TargetRir;
            set.IsUnilateral = setRequest.IsUnilateral;
        }

        context.PlanExerciseSets.RemoveRange(item.Sets.Where(set => set.Id != 0 && !used.Contains(set.Id)).ToList());
    }

    private static BusinessException UnknownItem(string field) =>
        new(ErrorMessages.BadRequest, new Dictionary<string, string[]> { [field] = [PlanMessages.UnknownItem] });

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
