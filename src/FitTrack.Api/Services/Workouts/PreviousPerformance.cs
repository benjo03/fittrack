using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Workouts;
using FitTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Workouts;

public sealed record PreviousSetRow(
    int ExerciseId,
    int WorkoutLogId,
    DateTime StartedAt,
    int ExerciseOrder,
    int Order,
    SetType SetType,
    decimal WeightKg,
    int? Reps,
    bool IsUnilateral,
    int? RepsLeft,
    int? RepsRight);

// What the client did last time, per exercise. A workout counts for an exercise when it is Completed and has a
// completed working set of it; warm-up sets come along but never make a workout count.
public static class PreviousPerformance
{
    // One query for all exercises: the completed sets of the newest UsualWeightSessions such workouts of each.
    public static IQueryable<PreviousSetRow> Query(FitTrackDbContext context, int userId, IReadOnlyList<int> exerciseIds) =>
        context.WorkoutSets
            .AsNoTracking()
            .Where(set => set.CompletedAt != null
                && exerciseIds.Contains(set.WorkoutLogExercise.ExerciseId)
                && set.WorkoutLogExercise.WorkoutLog.UserId == userId
                && set.WorkoutLogExercise.WorkoutLog.Status == WorkoutLogStatus.Completed
                && set.WorkoutLogExercise.Sets.Any(other => other.CompletedAt != null && other.SetType != SetType.WarmUp)
                && context.WorkoutLogs.Count(newer => newer.UserId == userId
                    && newer.Status == WorkoutLogStatus.Completed
                    && (newer.StartedAt > set.WorkoutLogExercise.WorkoutLog.StartedAt
                        || (newer.StartedAt == set.WorkoutLogExercise.WorkoutLog.StartedAt
                            && newer.Id > set.WorkoutLogExercise.WorkoutLogId))
                    && newer.Exercises.Any(item => item.ExerciseId == set.WorkoutLogExercise.ExerciseId
                        && item.Sets.Any(other => other.CompletedAt != null && other.SetType != SetType.WarmUp)))
                    < WorkoutLimits.UsualWeightSessions)
            .Select(set => new PreviousSetRow(
                set.WorkoutLogExercise.ExerciseId,
                set.WorkoutLogExercise.WorkoutLogId,
                set.WorkoutLogExercise.WorkoutLog.StartedAt,
                set.WorkoutLogExercise.Order,
                set.Order,
                set.SetType,
                set.WeightKg,
                set.Reps,
                set.IsUnilateral,
                set.RepsLeft,
                set.RepsRight));

    // By exercise id. It never queries.
    public static Dictionary<int, PreviousPerformanceResponse> Summarize(IReadOnlyList<PreviousSetRow> rows) =>
        rows.GroupBy(row => row.ExerciseId).ToDictionary(group => group.Key, group => ToResponse(group.ToList()));

    private static PreviousPerformanceResponse ToResponse(List<PreviousSetRow> rows)
    {
        var last = rows.OrderByDescending(row => row.StartedAt).ThenByDescending(row => row.WorkoutLogId).First().WorkoutLogId;
        var sets = rows
            .Where(row => row.WorkoutLogId == last)
            .OrderBy(row => row.ExerciseOrder)
            .ThenBy(row => row.Order)
            .Select(row => new PreviousSetResponse(row.SetType, row.WeightKg, row.Reps, row.IsUnilateral, row.RepsLeft, row.RepsRight))
            .ToList();

        // Warm-ups and bodyweight sets (0 kg) say nothing about the usual weight.
        var weighted = rows.Where(row => row.SetType != SetType.WarmUp && row.WeightKg > 0).ToList();
        if (weighted.Select(row => row.WorkoutLogId).Distinct().Count() < WorkoutLimits.UsualWeightMinSessions)
        {
            return new PreviousPerformanceResponse(sets, null, null);
        }

        var average = weighted.Average(row => row.WeightKg);
        return new PreviousPerformanceResponse(
            sets,
            average * (1 - WorkoutLimits.UsualWeightTolerance),
            average * (1 + WorkoutLimits.UsualWeightTolerance));
    }
}
