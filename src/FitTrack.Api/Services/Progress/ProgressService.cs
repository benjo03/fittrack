using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Progress;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Exercises;
using FitTrack.Api.Services.Workouts;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Progress;

// The progress of the signed in client. Days and weeks are UTC dates.
public sealed class ProgressService(FitTrackDbContext context, ICurrentUserService currentUser) : IProgressService
{
    public async Task<WeightProgressResponse> WeightAsync(ProgressRangeRequest request, CancellationToken cancellationToken)
    {
        var weeks = Weeks(request);
        var userId = currentUser.UserId;
        var now = DateTime.UtcNow;
        var first = DateOnly.FromDateTime(now).AddDays(1 - weeks * ProgressLimits.DaysPerWeek);
        var last = HealthLogLimits.LatestDate(now);

        var rows = await context.HealthLogs
            .AsNoTracking()
            .Where(log => log.UserId == userId && log.Date >= first && log.Date <= last)
            .GroupBy(log => log.Date)
            .OrderBy(group => group.Key)
            .Select(group => new { Date = group.Key, WeightKg = group.Average(log => log.WeightKg) })
            .ToListAsync(cancellationToken);
        var target = await context.UserGoals
            .AsNoTracking()
            .Where(goal => goal.UserId == userId && goal.IsCurrent)
            .Select(goal => new { goal.TargetWeightKg, goal.TargetDate })
            .SingleOrDefaultAsync(cancellationToken);

        return new WeightProgressResponse(
            rows.Select(row => new WeightPointResponse(row.Date, decimal.Round(row.WeightKg, HealthLogLimits.WeightDecimals))).ToList(),
            target?.TargetWeightKg,
            target?.TargetDate);
    }

    public async Task<VolumeProgressResponse> VolumeAsync(ProgressRangeRequest request, CancellationToken cancellationToken)
    {
        var weeks = Weeks(request);
        var userId = currentUser.UserId;
        var currentWeek = WeekStart(DateTime.UtcNow);
        var firstWeek = currentWeek.AddDays((1 - weeks) * ProgressLimits.DaysPerWeek);
        var from = firstWeek.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        // Grouped by day, not by week, because a day translates to SQL without provider-specific functions.
        var days = await CompletedSets(userId)
            .Where(set => set.CompletedAt != null
                && set.SetType != SetType.WarmUp
                && set.WorkoutLogExercise.WorkoutLog.StartedAt >= from)
            .GroupBy(set => new
            {
                Day = set.WorkoutLogExercise.WorkoutLog.StartedAt.Date,
                set.WorkoutLogExercise.Exercise.MuscleGroupId,
                MuscleGroupName = set.WorkoutLogExercise.Exercise.MuscleGroup.Name,
            })
            .Select(group => new
            {
                group.Key.Day,
                group.Key.MuscleGroupName,
                VolumeKg = group.AsQueryable().Sum(WorkoutVolume.SetVolume),
            })
            .ToListAsync(cancellationToken);

        var byWeek = days.ToLookup(row => WeekStart(row.Day));
        return new VolumeProgressResponse(Enumerable.Range(0, weeks)
            .Select(index => firstWeek.AddDays(index * ProgressLimits.DaysPerWeek))
            .Select(week => new WeekVolumeResponse(week, byWeek[week]
                .GroupBy(row => row.MuscleGroupName)
                .Select(group => new MuscleGroupVolumeResponse(group.Key, group.Sum(row => row.VolumeKg)))
                .OrderByDescending(group => group.VolumeKg)
                .ThenBy(group => group.MuscleGroupName)
                .ToList()))
            .ToList());
    }

    public async Task<PagedResult<ExerciseRecordResponse>> RecordsAsync(PagedRequest paging, CancellationToken cancellationToken)
    {
        var sets = CompletedSets(currentUser.UserId);
        var totalCount = await sets
            .Where(RecordCalculator.Counts)
            .Select(set => set.WorkoutLogExercise.ExerciseId)
            .Distinct()
            .CountAsync(cancellationToken);
        var rows = await RecordCalculator.PerExercise(sets)
            .Skip(paging.Skip)
            .Take(paging.PageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<ExerciseRecordResponse>
        {
            Items = rows
                .Select(row => new ExerciseRecordResponse(
                    row.ExerciseName,
                    row.MuscleGroupName,
                    ExerciseMappings.ImageUrl(row.ExerciseId, row.ImagePath),
                    row.MaxWeightKg,
                    row.MaxReps,
                    row.BestSetVolumeKg))
                .ToList(),
            Page = paging.Page,
            PageSize = paging.PageSize,
            TotalCount = totalCount,
        };
    }

    // Sets of the client's finished workouts. A workout in progress or a discarded one shows no progress.
    private IQueryable<WorkoutSet> CompletedSets(int userId) =>
        context.WorkoutSets
            .AsNoTracking()
            .Where(set => set.WorkoutLogExercise.WorkoutLog.UserId == userId
                && set.WorkoutLogExercise.WorkoutLog.Status == WorkoutLogStatus.Completed);

    private static int Weeks(ProgressRangeRequest request)
    {
        var weeks = request.Weeks ?? ProgressLimits.DefaultWeeks;
        if (!ProgressLimits.AllowedWeeks.Contains(weeks))
        {
            throw new BusinessException(
                ProgressMessages.Weeks,
                new Dictionary<string, string[]> { [ProgressMessages.WeeksField] = [ProgressMessages.Weeks] });
        }

        return weeks;
    }

    // Monday of the week of the given moment.
    private static DateOnly WeekStart(DateTime moment)
    {
        var day = DateOnly.FromDateTime(moment);
        return day.AddDays(-(((int)day.DayOfWeek + ProgressLimits.DaysPerWeek - (int)DayOfWeek.Monday) % ProgressLimits.DaysPerWeek));
    }
}
