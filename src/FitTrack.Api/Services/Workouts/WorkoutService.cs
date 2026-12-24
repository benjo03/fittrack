using System.Globalization;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Workouts;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Options;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Notifications;
using FitTrack.Api.Services.Progress;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Services.Workouts;

public sealed class WorkoutService(
    FitTrackDbContext context,
    ICurrentUserService currentUser,
    IWorkoutStateMachine stateMachine,
    INotificationService notifications,
    IOptions<BusinessRulesOptions> rules,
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
            for (var index = 0; index < source.Exercises.Count; index++)
            {
                log.Exercises.Add(new WorkoutLogExercise
                {
                    ExerciseId = source.Exercises[index].ExerciseId,
                    PlanExerciseId = source.Exercises[index].PlanExerciseId,
                    Order = index,
                });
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

    public async Task<PagedResult<WorkoutHistoryItemResponse>> HistoryAsync(PagedRequest paging, WorkoutHistoryFilter filter, CancellationToken cancellationToken)
    {
        var from = filter.From is { } start ? AsUtc(start) : (DateTime?)null;
        var to = filter.To is { } end ? AsUtc(end) : (DateTime?)null;
        if (from is not null && to is not null && to <= from)
        {
            throw new BusinessException(
                WorkoutMessages.HistoryRange,
                new Dictionary<string, string[]> { [WorkoutMessages.HistoryToField] = [WorkoutMessages.HistoryRange] });
        }

        var userId = currentUser.UserId;
        var query = context.WorkoutLogs
            .AsNoTracking()
            .Where(log => log.UserId == userId && log.Status == WorkoutLogStatus.Completed);
        if (from is { } lower)
        {
            query = query.Where(log => log.StartedAt >= lower);
        }

        if (to is { } upper)
        {
            query = query.Where(log => log.StartedAt < upper);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var page = await query
            .OrderByDescending(log => log.StartedAt)
            .ThenByDescending(log => log.Id)
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .Select(log => new { log.Id, log.Name, log.StartedAt, log.EndedAt })
            .ToListAsync(cancellationToken);

        var ids = page.Select(log => log.Id).ToList();
        var exerciseCounts = await context.WorkoutLogExercises
            .AsNoTracking()
            .Where(exercise => ids.Contains(exercise.WorkoutLogId))
            .GroupBy(exercise => exercise.WorkoutLogId)
            .Select(group => new { LogId = group.Key, Count = group.Count() })
            .ToDictionaryAsync(row => row.LogId, row => row.Count, cancellationToken);
        var setTotals = await context.WorkoutSets
            .AsNoTracking()
            .Where(set => ids.Contains(set.WorkoutLogExercise.WorkoutLogId))
            .GroupBy(set => set.WorkoutLogExercise.WorkoutLogId)
            .Select(group => new
            {
                LogId = group.Key,
                Completed = group.Count(set => set.CompletedAt != null),
                Volume = group.AsQueryable().Sum(WorkoutVolume.SetVolume),
            })
            .ToDictionaryAsync(row => row.LogId, cancellationToken);

        var items = page
            .Select(log => new WorkoutHistoryItemResponse(
                log.Id,
                log.Name,
                log.StartedAt,
                log.EndedAt ?? log.StartedAt,
                exerciseCounts.GetValueOrDefault(log.Id),
                setTotals.TryGetValue(log.Id, out var totals) ? totals.Completed : 0,
                totals?.Volume ?? 0m))
            .ToList();

        return new PagedResult<WorkoutHistoryItemResponse>
        {
            Items = items,
            Page = paging.Page,
            PageSize = paging.PageSize,
            TotalCount = totalCount,
        };
    }

    public async Task<WorkoutResponse> GetAsync(int workoutId, CancellationToken cancellationToken)
    {
        var response = await ReadAsync(workoutId, cancellationToken);
        return response.Status == WorkoutLogStatus.Completed ? response : throw new NotFoundException(WorkoutMessages.NotFound);
    }

    public async Task<WorkoutResponse> AddExerciseAsync(int workoutId, AddWorkoutExerciseRequest request, CancellationToken cancellationToken)
    {
        var log = await LoadForEditAsync(workoutId, cancellationToken);

        await EnsureExerciseAvailableAsync(request.ExerciseId, cancellationToken);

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

    public async Task<WorkoutResponse> SwapExerciseAsync(int workoutId, int exerciseId, SwapWorkoutExerciseRequest request, CancellationToken cancellationToken)
    {
        var log = await LoadForEditAsync(workoutId, cancellationToken);
        var item = FindExercise(log, exerciseId);

        await EnsureExerciseAvailableAsync(request.ExerciseId, cancellationToken);
        if (log.Exercises.Any(other => other.ExerciseId == request.ExerciseId))
        {
            throw new ConflictException(WorkoutMessages.ExerciseAlreadyAdded);
        }

        // The position and the link to the plan exercise stay. The sets of the replaced exercise go with it.
        context.WorkoutSets.RemoveRange(item.Sets);
        item.Sets.Clear();
        item.ExerciseId = request.ExerciseId;
        await context.SaveChangesAsync(cancellationToken);

        logger.LogInformation("User {UserId} swapped an exercise in workout {WorkoutId}", currentUser.UserId, workoutId);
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
            IsUnilateral = request.IsUnilateral,
            RepsLeft = request.RepsLeft,
            RepsRight = request.RepsRight,
            Rir = request.Rir,
        });
        await context.SaveChangesAsync(cancellationToken);
        return await ReadAsync(workoutId, cancellationToken);
    }

    public async Task<WorkoutResponse> UpdateSetAsync(int workoutId, int exerciseId, int setId, WorkoutSetRequest request, CancellationToken cancellationToken)
    {
        // Also allowed on a finished workout: a mistake in a past set can be corrected. CompletedAt never changes.
        var log = await LoadForEditAsync(workoutId, cancellationToken, allowCompleted: true);
        var set = FindSet(FindExercise(log, exerciseId), setId);

        set.SetType = request.SetType;
        set.WeightKg = request.WeightKg;
        set.Reps = request.Reps;
        set.IsUnilateral = request.IsUnilateral;
        set.RepsLeft = request.RepsLeft;
        set.RepsRight = request.RepsRight;
        set.Rir = request.Rir;
        await context.SaveChangesAsync(cancellationToken);
        return await ReadAsync(workoutId, cancellationToken);
    }

    public async Task<WorkoutResponse> RemoveSetAsync(int workoutId, int exerciseId, int setId, CancellationToken cancellationToken)
    {
        var log = await LoadForEditAsync(workoutId, cancellationToken, allowCompleted: true);
        var item = FindExercise(log, exerciseId);
        var set = FindSet(item, setId);

        // A finished workout keeps at least one completed set, the same rule that lets it be finished.
        if (log.Status == WorkoutLogStatus.Completed
            && set.CompletedAt is not null
            && log.Exercises.SelectMany(exercise => exercise.Sets).Count(other => other.CompletedAt != null) == 1)
        {
            throw new BusinessException(WorkoutMessages.LastCompletedSet);
        }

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

    // Only in a workout in progress. The values stay; completing the set again gives it a new time.
    public async Task<WorkoutResponse> UncompleteSetAsync(int workoutId, int exerciseId, int setId, CancellationToken cancellationToken)
    {
        var log = await LoadForEditAsync(workoutId, cancellationToken);
        var set = FindSet(FindExercise(log, exerciseId), setId);

        set.CompletedAt = null;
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

        var routineUpdates = request.UpdateRoutine ? await LoadRoutineUpdatesAsync(log, cancellationToken) : [];

        var endedAt = request.EndMode switch
        {
            WorkoutEndMode.Custom => AsUtc(request.EndedAt!.Value),
            WorkoutEndMode.LastSet => completedTimes.Max(),
            _ => (DateTime?)null,
        };
        // Read before the status changes, and used for both the notification and the response.
        var records = await DetectRecordsAsync(log, cancellationToken);
        var recordBody = records.Count > 0 ? await RecordBodyAsync(log, records, cancellationToken) : null;

        stateMachine.Apply(log, WorkoutLogStatus.Completed, currentUser.UserId, DateTime.UtcNow, endedAt, completedTimes.Max());
        foreach (var update in routineUpdates)
        {
            update.PlanExercise.ExerciseId = update.ExerciseId;
        }

        if (recordBody is not null)
        {
            notifications.Stage(currentUser.UserId, NotificationType.PersonalRecord, NotificationMessages.PersonalRecordTitle, recordBody, log.Id);
        }

        // The status change, the plan edit and the notification are one SaveChanges, so they succeed or fail together.
        try
        {
            await SaveStatusChangeAsync(cancellationToken);
        }
        catch
        {
            notifications.DiscardStaged();
            throw;
        }

        await notifications.PushStagedAsync(cancellationToken);

        logger.LogInformation(
            "User {UserId} finished workout {WorkoutId}, routine exercises updated: {RoutineUpdates}",
            currentUser.UserId,
            workoutId,
            routineUpdates.Count);
        return await ReadAsync(workoutId, cancellationToken, records);
    }

    public async Task<WorkoutResponse> UpdateEndTimeAsync(int workoutId, UpdateWorkoutEndRequest request, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var log = await context.WorkoutLogs
            .AsSplitQuery()
            .Include(item => item.Exercises).ThenInclude(exercise => exercise.Sets)
            .SingleOrDefaultAsync(item => item.Id == workoutId && item.UserId == userId, cancellationToken)
            ?? throw new NotFoundException(WorkoutMessages.NotFound);

        var lastSet = log.Exercises.SelectMany(exercise => exercise.Sets).Max(set => set.CompletedAt);
        stateMachine.AdjustEnd(log, userId, DateTime.UtcNow, AsUtc(request.EndedAt!.Value), lastSet);
        await SaveStatusChangeAsync(cancellationToken);

        logger.LogInformation("User {UserId} set the end time of workout {WorkoutId}", userId, workoutId);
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

    private sealed record RoutineUpdate(PlanExercise PlanExercise, int ExerciseId);

    // The net swaps of an own-plan workout: plan exercises whose CURRENT exercise differs from the one in the workout.
    // A swap that was undone and a plan exercise that was deleted (its reference is cleared) are not listed.
    private async Task<List<RoutineUpdate>> LoadRoutineUpdatesAsync(WorkoutLog log, CancellationToken cancellationToken)
    {
        if (log.ClientPlanId is not null || log.PlanWorkoutId is null)
        {
            throw new BusinessException(WorkoutMessages.RoutineUpdateNotAllowed);
        }

        var userId = currentUser.UserId;
        var byPlanExercise = log.Exercises
            .Where(item => item.PlanExerciseId != null)
            .ToDictionary(item => item.PlanExerciseId!.Value, item => item.ExerciseId);
        var ids = byPlanExercise.Keys.ToList();
        var planExercises = await context.PlanExercises
            .Where(item => ids.Contains(item.Id) && !item.PlanWorkout.Plan.IsDeleted && item.PlanWorkout.Plan.OwnerClientId == userId)
            .ToListAsync(cancellationToken);

        var updates = planExercises
            .Where(item => item.ExerciseId != byPlanExercise[item.Id])
            .Select(item => new RoutineUpdate(item, byPlanExercise[item.Id]))
            .ToList();
        return updates.Count > 0 ? updates : throw new BusinessException(WorkoutMessages.RoutineUpdateNothing);
    }

    // A catalog exercise or the caller's own custom one; deleted exercises and other users' custom ones do not exist.
    private async Task EnsureExerciseAvailableAsync(int exerciseId, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        var available = await context.Exercises.AnyAsync(
            exercise => exercise.Id == exerciseId
                && !exercise.IsDeleted
                && (!exercise.IsCustom || exercise.CreatedById == userId),
            cancellationToken);
        if (!available)
        {
            throw new BusinessException(
                WorkoutMessages.ExerciseUnavailable,
                new Dictionary<string, string[]> { [WorkoutMessages.ExerciseIdField] = [WorkoutMessages.ExerciseUnavailable] });
        }
    }

    private IQueryable<WorkoutLog> ActiveWorkouts(int userId) =>
        context.WorkoutLogs.Where(log => log.UserId == userId && log.Status == WorkoutLogStatus.InProgress);

    // The workout with its exercises and sets, tracked, only when it is the caller's and still in progress
    // (or Completed, when the edit is one that a finished workout allows). A Discarded one never changes.
    private async Task<WorkoutLog> LoadForEditAsync(int workoutId, CancellationToken cancellationToken, bool allowCompleted = false)
    {
        var userId = currentUser.UserId;
        var log = await context.WorkoutLogs
            .AsSplitQuery()
            .Include(item => item.Exercises).ThenInclude(exercise => exercise.Sets)
            .SingleOrDefaultAsync(item => item.Id == workoutId && item.UserId == userId, cancellationToken)
            ?? throw new NotFoundException(WorkoutMessages.NotFound);

        var editable = log.Status == WorkoutLogStatus.InProgress
            || (allowCompleted && log.Status == WorkoutLogStatus.Completed);
        if (!editable)
        {
            throw new ConflictException(WorkoutMessages.NotInProgress);
        }

        return log;
    }

    private async Task<Dictionary<int, IReadOnlyList<RecordType>>> DetectRecordsAsync(WorkoutLog log, CancellationToken cancellationToken)
    {
        var exerciseIds = log.Exercises
            .Where(item => item.Sets.Any(RecordCalculator.IsCounted))
            .Select(item => item.ExerciseId)
            .Distinct()
            .ToList();
        if (log.Status == WorkoutLogStatus.Discarded || exerciseIds.Count == 0)
        {
            return [];
        }

        var baselines = await PersonalRecords.Baselines(context, log, exerciseIds)
            .ToDictionaryAsync(best => best.ExerciseId, cancellationToken);
        return PersonalRecords.Detect(log.Exercises, baselines);
    }

    // The exercises with a record, in the order of the workout, each with the kinds of record it beat.
    private async Task<string> RecordBodyAsync(
        WorkoutLog log,
        IReadOnlyDictionary<int, IReadOnlyList<RecordType>> records,
        CancellationToken cancellationToken)
    {
        var beaten = log.Exercises
            .OrderBy(item => item.Order)
            .GroupBy(item => item.ExerciseId)
            .Select(entries => new
            {
                ExerciseId = entries.Key,
                Types = entries
                    .SelectMany(item => item.Sets)
                    .SelectMany(set => records.GetValueOrDefault(set.Id) ?? [])
                    .Distinct()
                    .Order()
                    .ToList(),
            })
            .Where(item => item.Types.Count > 0)
            .ToList();
        var ids = beaten.Select(item => item.ExerciseId).ToList();
        var names = await context.Exercises
            .AsNoTracking()
            .Where(exercise => ids.Contains(exercise.Id))
            .ToDictionaryAsync(exercise => exercise.Id, exercise => exercise.Name, cancellationToken);

        return NotificationMessages.PersonalRecordBody(
            beaten.Select(item => (names[item.ExerciseId], (IReadOnlyList<RecordType>)item.Types)).ToList());
    }

    private async Task<WorkoutResponse> ReadAsync(
        int workoutId,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<int, IReadOnlyList<RecordType>>? records = null)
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

        var options = new List<RoutineUpdateOptionResponse>();
        if (log.Status == WorkoutLogStatus.InProgress && log.ClientPlanId is null && log.PlanWorkoutId is not null)
        {
            // One query: the plan exercise as it is now against the exercise in the workout.
            options = await context.WorkoutLogExercises
                .AsNoTracking()
                .Where(item => item.WorkoutLogId == workoutId && item.PlanExerciseId != null)
                .Join(context.PlanExercises, item => item.PlanExerciseId, plan => plan.Id, (item, plan) => new { item, plan })
                .Where(row => row.plan.ExerciseId != row.item.ExerciseId
                    && !row.plan.PlanWorkout.Plan.IsDeleted
                    && row.plan.PlanWorkout.Plan.OwnerClientId == userId)
                .OrderBy(row => row.item.Order)
                .Select(row => new RoutineUpdateOptionResponse(row.plan.Exercise.Name, row.item.Exercise.Name))
                .ToListAsync(cancellationToken);
        }

        var previous = new Dictionary<int, PreviousPerformanceResponse>();
        if (log.Status == WorkoutLogStatus.InProgress && log.Exercises.Count > 0)
        {
            var exerciseIds = log.Exercises.Select(item => item.ExerciseId).ToList();
            var rows = await PreviousPerformance.Query(context, userId, exerciseIds).ToListAsync(cancellationToken);
            previous = PreviousPerformance.Summarize(rows);
        }

        records ??= await DetectRecordsAsync(log, cancellationToken);

        return WorkoutMappings.ToResponse(log, targets, options, IsForgotten(log, DateTime.UtcNow), previous, records);
    }

    // In progress and idle for longer than the configured time, counted from the last completed set or the start.
    private bool IsForgotten(WorkoutLog log, DateTime now)
    {
        if (log.Status != WorkoutLogStatus.InProgress)
        {
            return false;
        }

        var lastActivity = log.Exercises.SelectMany(exercise => exercise.Sets).Max(set => set.CompletedAt) ?? log.StartedAt;
        return now - lastActivity > TimeSpan.FromMinutes(rules.Value.WorkoutForgottenThresholdMinutes);
    }

    private sealed record PlanSourceExercise(int ExerciseId, int PlanExerciseId);

    private sealed record PlanSource(string Name, int? ClientPlanId, List<PlanSourceExercise> Exercises);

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
                Exercises = workout.Exercises
                    .OrderBy(exercise => exercise.Order)
                    .Select(exercise => new PlanSourceExercise(exercise.ExerciseId, exercise.Id))
                    .ToList(),
            })
            .SingleOrDefaultAsync(cancellationToken)
            ?? throw new NotFoundException(WorkoutMessages.PlanWorkoutNotFound);

        if (row.OwnerClientId == userId)
        {
            return new PlanSource(row.Name, null, row.Exercises);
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

        return new PlanSource(row.Name, clientPlan.Id, row.Exercises);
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
