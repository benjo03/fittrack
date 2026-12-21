using System.Globalization;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Workouts;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.CurrentUser;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Workouts;

public sealed class WorkoutService(
    FitTrackDbContext context,
    ICurrentUserService currentUser,
    IWorkoutStateMachine stateMachine,
    ILogger<WorkoutService> logger) : IWorkoutService
{
    public async Task<WorkoutResponse> StartAsync(StartWorkoutRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        if (await ActiveWorkouts(userId).AnyAsync(cancellationToken))
        {
            throw new ConflictException(WorkoutMessages.AlreadyActive);
        }

        var now = DateTime.UtcNow;
        var log = new WorkoutLog
        {
            UserId = userId,
            Status = WorkoutLogStatus.InProgress,
            StartedAt = now,
            CreatedAt = now,
            Name = request.Name ?? WorkoutMessages.DefaultName,
        };

        if (request.PlanWorkoutId is { } planWorkoutId)
        {
            var source = await ResolvePlanWorkoutAsync(planWorkoutId, userId, cancellationToken);
            log.PlanWorkoutId = planWorkoutId;
            log.ClientPlanId = source.ClientPlanId;
            log.Name = request.Name ?? source.Name;
            for (var index = 0; index < source.ExerciseIds.Count; index++)
            {
                log.Exercises.Add(new WorkoutLogExercise { ExerciseId = source.ExerciseIds[index], Order = index });
            }
        }

        context.WorkoutLogs.Add(log);
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsUniqueViolation())
        {
            // Two starts at the same moment pass the check above together. The unique index lets only one through.
            throw new ConflictException(WorkoutMessages.AlreadyActive);
        }

        logger.LogInformation("User {UserId} started workout {WorkoutId}", userId, log.Id);
        return await ReadAsync(log.Id, cancellationToken);
    }

    public async Task<WorkoutResponse?> GetActiveAsync(CancellationToken cancellationToken)
    {
        var id = await ActiveWorkouts(currentUser.UserId)
            .Select(log => (int?)log.Id)
            .SingleOrDefaultAsync(cancellationToken);

        return id is null ? null : await ReadAsync(id.Value, cancellationToken);
    }

    public async Task<WorkoutResponse> AddExerciseAsync(int workoutId, AddWorkoutExerciseRequest request, CancellationToken cancellationToken)
    {
        var log = await LoadForEditAsync(workoutId, cancellationToken);
        var userId = currentUser.UserId;

        // A catalog exercise or the caller's own custom one; deleted exercises and other users' custom ones do not exist.
        var available = await context.Exercises.AnyAsync(
            exercise => exercise.Id == request.ExerciseId
                && !exercise.IsDeleted
                && (!exercise.IsCustom || exercise.CreatedById == userId),
            cancellationToken);
        if (!available)
        {
            throw new BusinessException(
                WorkoutMessages.ExerciseUnavailable,
                new Dictionary<string, string[]> { [WorkoutMessages.ExerciseIdField] = [WorkoutMessages.ExerciseUnavailable] });
        }

        if (log.Exercises.Any(item => item.ExerciseId == request.ExerciseId))
        {
            throw new ConflictException(WorkoutMessages.ExerciseAlreadyAdded);
        }

        if (log.Exercises.Count >= WorkoutLimits.MaxExercises)
        {
            throw new BusinessException(string.Format(CultureInfo.InvariantCulture, WorkoutMessages.ExercisesLimitFormat, WorkoutLimits.MaxExercises));
        }

        log.Exercises.Add(new WorkoutLogExercise { ExerciseId = request.ExerciseId, Order = log.Exercises.Count });
        await context.SaveChangesAsync(cancellationToken);
        return await ReadAsync(workoutId, cancellationToken);
    }

    public async Task<WorkoutResponse> RemoveExerciseAsync(int workoutId, int exerciseId, CancellationToken cancellationToken)
    {
        var log = await LoadForEditAsync(workoutId, cancellationToken);
        var item = FindExercise(log, exerciseId);

        // Its sets go with it (cascade). The remaining exercises close the gap.
        context.WorkoutLogExercises.Remove(item);
        log.Exercises.Remove(item);
        Renumber(log.Exercises.OrderBy(exercise => exercise.Order).ToList());
        await context.SaveChangesAsync(cancellationToken);
        return await ReadAsync(workoutId, cancellationToken);
    }

    // Changes only the order of this workout's log. The plan the workout started from is never touched.
    public async Task<WorkoutResponse> ReorderExercisesAsync(int workoutId, ReorderExercisesRequest request, CancellationToken cancellationToken)
    {
        var log = await LoadForEditAsync(workoutId, cancellationToken);

        var current = log.Exercises.Select(exercise => exercise.Id).Order().ToList();
        if (!request.ExerciseIds.Order().SequenceEqual(current))
        {
            throw new BusinessException(
                WorkoutMessages.OrderMismatch,
                new Dictionary<string, string[]> { [WorkoutMessages.ExerciseIdsField] = [WorkoutMessages.OrderMismatch] });
        }

        var byId = log.Exercises.ToDictionary(exercise => exercise.Id);
        for (var index = 0; index < request.ExerciseIds.Count; index++)
        {
            byId[request.ExerciseIds[index]].Order = index;
        }

        await context.SaveChangesAsync(cancellationToken);
        return await ReadAsync(workoutId, cancellationToken);
    }

    public async Task<WorkoutResponse> AddSetAsync(int workoutId, int exerciseId, WorkoutSetRequest request, CancellationToken cancellationToken)
    {
        var log = await LoadForEditAsync(workoutId, cancellationToken);
        var item = FindExercise(log, exerciseId);
        if (item.Sets.Count >= WorkoutLimits.MaxSetsPerExercise)
        {
            throw new BusinessException(string.Format(CultureInfo.InvariantCulture, WorkoutMessages.SetsLimitFormat, WorkoutLimits.MaxSetsPerExercise));
        }

        item.Sets.Add(new WorkoutSet
        {
            Order = item.Sets.Count,
            SetType = request.SetType,
            WeightKg = request.WeightKg,
            Reps = request.Reps,
            Rir = request.Rir,
        });
        await context.SaveChangesAsync(cancellationToken);
        return await ReadAsync(workoutId, cancellationToken);
    }

    public async Task<WorkoutResponse> UpdateSetAsync(int workoutId, int exerciseId, int setId, WorkoutSetRequest request, CancellationToken cancellationToken)
    {
        var log = await LoadForEditAsync(workoutId, cancellationToken);
        var set = FindSet(FindExercise(log, exerciseId), setId);

        set.SetType = request.SetType;
        set.WeightKg = request.WeightKg;
        set.Reps = request.Reps;
        set.Rir = request.Rir;
        await context.SaveChangesAsync(cancellationToken);
        return await ReadAsync(workoutId, cancellationToken);
    }

    public async Task<WorkoutResponse> RemoveSetAsync(int workoutId, int exerciseId, int setId, CancellationToken cancellationToken)
    {
        var log = await LoadForEditAsync(workoutId, cancellationToken);
        var item = FindExercise(log, exerciseId);
        var set = FindSet(item, setId);

        context.WorkoutSets.Remove(set);
        item.Sets.Remove(set);
        Renumber(item.Sets.OrderBy(other => other.Order).ToList());
        await context.SaveChangesAsync(cancellationToken);
        return await ReadAsync(workoutId, cancellationToken);
    }

    // Completing a set twice keeps the first time.
    public async Task<WorkoutResponse> CompleteSetAsync(int workoutId, int exerciseId, int setId, CancellationToken cancellationToken)
    {
        var log = await LoadForEditAsync(workoutId, cancellationToken);
        var set = FindSet(FindExercise(log, exerciseId), setId);

        set.CompletedAt ??= DateTime.UtcNow;
        await context.SaveChangesAsync(cancellationToken);
        return await ReadAsync(workoutId, cancellationToken);
    }

    public async Task<WorkoutResponse> FinishAsync(int workoutId, FinishWorkoutRequest request, CancellationToken cancellationToken)
    {
        var log = await LoadForEditAsync(workoutId, cancellationToken);

        var completedTimes = log.Exercises.SelectMany(exercise => exercise.Sets).Where(set => set.CompletedAt != null).Select(set => set.CompletedAt!.Value).ToList();
        if (completedTimes.Count == 0)
        {
            throw new BusinessException(WorkoutMessages.NoCompletedSet);
        }

        var endedAt = request.EndedAt is { } value ? AsUtc(value) : (DateTime?)null;
        stateMachine.Apply(log, WorkoutLogStatus.Completed, currentUser.UserId, DateTime.UtcNow, endedAt, completedTimes.Max());
        await SaveStatusChangeAsync(cancellationToken);

        logger.LogInformation("User {UserId} finished workout {WorkoutId}", currentUser.UserId, workoutId);
        return await ReadAsync(workoutId, cancellationToken);
    }

    // The workout stays in the database with the status Discarded; it is never shown in the history.
    public async Task<WorkoutResponse> DiscardAsync(int workoutId, CancellationToken cancellationToken)
    {
        var log = await LoadForEditAsync(workoutId, cancellationToken);

        stateMachine.Apply(log, WorkoutLogStatus.Discarded, currentUser.UserId, DateTime.UtcNow, null, null);
        await SaveStatusChangeAsync(cancellationToken);

        logger.LogInformation("User {UserId} discarded workout {WorkoutId}", currentUser.UserId, workoutId);
        return await ReadAsync(workoutId, cancellationToken);
    }

    private IQueryable<WorkoutLog> ActiveWorkouts(int userId) =>
        context.WorkoutLogs.Where(log => log.UserId == userId && log.Status == WorkoutLogStatus.InProgress);

    // The workout with its exercises and sets, tracked, only when it is the caller's and still in progress.
    private async Task<WorkoutLog> LoadForEditAsync(int workoutId, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var log = await context.WorkoutLogs
            .AsSplitQuery()
            .Include(item => item.Exercises).ThenInclude(exercise => exercise.Sets)
            .SingleOrDefaultAsync(item => item.Id == workoutId && item.UserId == userId, cancellationToken)
            ?? throw new NotFoundException(WorkoutMessages.NotFound);

        if (log.Status != WorkoutLogStatus.InProgress)
        {
            throw new ConflictException(WorkoutMessages.NotInProgress);
        }

        return log;
    }

    private async Task<WorkoutResponse> ReadAsync(int workoutId, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var log = await context.WorkoutLogs
            .AsNoTracking()
            .AsSplitQuery()
            .Include(item => item.Exercises).ThenInclude(exercise => exercise.Sets)
            .Include(item => item.Exercises).ThenInclude(exercise => exercise.Exercise).ThenInclude(exercise => exercise.MuscleGroup)
            .SingleOrDefaultAsync(item => item.Id == workoutId && item.UserId == userId, cancellationToken)
            ?? throw new NotFoundException(WorkoutMessages.NotFound);

        var targets = new Dictionary<int, IReadOnlyList<PlanTargetResponse>>();
        if (log.PlanWorkoutId is { } planWorkoutId)
        {
            var rows = await context.PlanExercises
                .AsNoTracking()
                .Where(item => item.PlanWorkoutId == planWorkoutId)
                .OrderBy(item => item.Order)
                .Select(item => new
                {
                    item.ExerciseId,
                    Sets = item.Sets
                        .OrderBy(set => set.Order)
                        .Select(set => new PlanTargetResponse(set.Order, set.SetType, set.TargetReps, set.TargetRepsMax, set.TargetRir, set.IsUnilateral))
                        .ToList(),
                })
                .ToListAsync(cancellationToken);

            foreach (var row in rows)
            {
                targets.TryAdd(row.ExerciseId, row.Sets);
            }
        }

        return WorkoutMappings.ToResponse(log, targets);
    }

    private sealed record PlanSource(string Name, int? ClientPlanId, List<int> ExerciseIds);

    // A plan workout of the caller's own plan, or of the personal copy of a Confirmed ClientPlan of the caller.
    // Anyone else's plan workout, a trainer's catalog plan and a deleted plan do not exist for the caller.
    private async Task<PlanSource> ResolvePlanWorkoutAsync(int planWorkoutId, int userId, CancellationToken cancellationToken)
    {
        var row = await context.PlanWorkouts
            .AsNoTracking()
            .Where(workout => workout.Id == planWorkoutId && !workout.Plan.IsDeleted)
            .Select(workout => new
            {
                workout.Name,
                workout.PlanId,
                workout.Plan.OwnerClientId,
                ExerciseIds = workout.Exercises.OrderBy(exercise => exercise.Order).Select(exercise => exercise.ExerciseId).ToList(),
            })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(WorkoutMessages.PlanWorkoutNotFound);

        if (row.OwnerClientId == userId)
        {
            return new PlanSource(row.Name, null, row.ExerciseIds);
        }

        var clientPlan = await context.ClientPlans
            .AsNoTracking()
            .Where(item => item.PersonalPlanId == row.PlanId && item.ClientId == userId)
            .Select(item => new { item.Id, item.Status })
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(WorkoutMessages.PlanWorkoutNotFound);

        if (clientPlan.Status != ClientPlanStatus.Confirmed)
        {
            throw new ConflictException(WorkoutMessages.PlanNotActive);
        }

        return new PlanSource(row.Name, clientPlan.Id, row.ExerciseIds);
    }

    private async Task SaveStatusChangeAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new ConflictException(WorkoutMessages.ConcurrentChange);
        }
    }

    private static WorkoutLogExercise FindExercise(WorkoutLog log, int exerciseId) =>
        log.Exercises.SingleOrDefault(item => item.Id == exerciseId) ?? throw new NotFoundException(WorkoutMessages.ExerciseNotFound);

    private static WorkoutSet FindSet(WorkoutLogExercise exercise, int setId) =>
        exercise.Sets.SingleOrDefault(item => item.Id == setId) ?? throw new NotFoundException(WorkoutMessages.SetNotFound);

    private static void Renumber(List<WorkoutLogExercise> items)
    {
        for (var index = 0; index < items.Count; index++)
        {
            items[index].Order = index;
        }
    }

    private static void Renumber(List<WorkoutSet> items)
    {
        for (var index = 0; index < items.Count; index++)
        {
            items[index].Order = index;
        }
    }

    // A time with an offset arrives converted to UTC; a time without one is read as UTC.
    private static DateTime AsUtc(DateTime value) =>
        value.Kind == DateTimeKind.Local ? value.ToUniversalTime() : DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
