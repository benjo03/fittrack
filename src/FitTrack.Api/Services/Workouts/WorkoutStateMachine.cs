using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;

namespace FitTrack.Api.Services.Workouts;

public sealed class WorkoutStateMachine(FitTrackDbContext context) : IWorkoutStateMachine
{
    // The one table of allowed changes. Both ends are final.
    private static readonly HashSet<(WorkoutLogStatus From, WorkoutLogStatus To)> Allowed =
    [
        (WorkoutLogStatus.InProgress, WorkoutLogStatus.Completed),
        (WorkoutLogStatus.InProgress, WorkoutLogStatus.Discarded),
    ];

    public void Apply(WorkoutLog log, WorkoutLogStatus target, int actorUserId, DateTime now, DateTime? endedAt, DateTime? lastSetCompletedAt)
    {
        if (log.UserId != actorUserId)
        {
            throw new ForbiddenException(ErrorMessages.Forbidden);
        }

        var from = log.Status;
        if (!Allowed.Contains((from, target)))
        {
            throw new ConflictException(WorkoutMessages.NotInProgress);
        }

        var end = now;
        if (target == WorkoutLogStatus.Completed)
        {
            end = ValidateEnd(log, now, endedAt, lastSetCompletedAt);
            if (end != now)
            {
                log.OriginalEndedAt = now;
                log.EndAdjustedAt = now;
            }
        }

        log.Status = target;
        log.EndedAt = end;
        context.WorkoutLogStatusChanges.Add(new WorkoutLogStatusChange
        {
            WorkoutLog = log,
            FromStatus = from,
            ToStatus = target,
            ChangedById = actorUserId,
            ChangedAt = now,
        });
    }

    public void AdjustEnd(WorkoutLog log, int actorUserId, DateTime now, DateTime endedAt, DateTime? lastSetCompletedAt)
    {
        if (log.UserId != actorUserId)
        {
            throw new ForbiddenException(ErrorMessages.Forbidden);
        }

        if (log.Status != WorkoutLogStatus.Completed)
        {
            throw new ConflictException(WorkoutMessages.EndTimeOnlyCompleted);
        }

        if (endedAt == log.EndedAt)
        {
            return;
        }

        var end = ValidateEnd(log, now, endedAt, lastSetCompletedAt);
        log.OriginalEndedAt ??= log.EndedAt;
        log.EndedAt = end;
        log.EndAdjustedAt = now;
    }

    // After the start, not later than the server time plus the clock skew, not before the last completed set.
    private static DateTime ValidateEnd(WorkoutLog log, DateTime now, DateTime? endedAt, DateTime? lastSetCompletedAt)
    {
        var end = endedAt ?? now;
        string? error = null;
        if (end <= log.StartedAt)
        {
            error = WorkoutMessages.EndedAtNotAfterStart;
        }
        else if (end > now + WorkoutLimits.ClockSkew)
        {
            error = WorkoutMessages.EndedAtInFuture;
        }
        else if (lastSetCompletedAt is { } lastSet && end < lastSet)
        {
            error = WorkoutMessages.EndedAtBeforeLastSet;
        }

        if (error is not null)
        {
            throw new BusinessException(error, new Dictionary<string, string[]> { [WorkoutMessages.EndedAtField] = [error] });
        }

        return end;
    }
}
