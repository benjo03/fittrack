using FitTrack.Api.Data;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Progress;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Services.Workouts;

// The records of one workout, computed from its completed sets and never stored, so an edit cannot leave a stale one.
public static class PersonalRecords
{
    // One query for all exercises. A workout in progress is measured against every Completed workout of the user,
    // a finished one only against those that started before it, so a newer workout never changes its records.
    public static IQueryable<ExerciseBest> Baselines(FitTrackDbContext context, WorkoutLog log, IReadOnlyList<int> exerciseIds)
    {
        var sets = context.WorkoutSets
            .AsNoTracking()
            .Where(set => set.WorkoutLogExercise.WorkoutLog.UserId == log.UserId
                && set.WorkoutLogExercise.WorkoutLog.Status == WorkoutLogStatus.Completed
                && set.WorkoutLogExercise.WorkoutLogId != log.Id
                && exerciseIds.Contains(set.WorkoutLogExercise.ExerciseId));
        if (log.Status == WorkoutLogStatus.Completed)
        {
            sets = sets.Where(set => set.WorkoutLogExercise.WorkoutLog.StartedAt < log.StartedAt
                || (set.WorkoutLogExercise.WorkoutLog.StartedAt == log.StartedAt && set.WorkoutLogExercise.WorkoutLogId < log.Id));
        }

        return RecordCalculator.Bests(sets);
    }

    // By set id, only for sets that hold a record. A set has to be strictly better than the baseline and than the sets
    // completed before it in this workout. An exercise without a baseline was never done before and has no record.
    // A plan workout can hold the same exercise twice; its sets then count as one exercise. It never queries.
    public static Dictionary<int, IReadOnlyList<RecordType>> Detect(
        IEnumerable<WorkoutLogExercise> exercises,
        IReadOnlyDictionary<int, ExerciseBest> baselines)
    {
        var records = new Dictionary<int, IReadOnlyList<RecordType>>();
        foreach (var entries in exercises.GroupBy(exercise => exercise.ExerciseId))
        {
            if (!baselines.TryGetValue(entries.Key, out var best))
            {
                continue;
            }

            var sets = entries
                .SelectMany(entry => entry.Sets)
                .Where(RecordCalculator.IsCounted)
                .OrderBy(set => set.CompletedAt)
                .ThenBy(set => set.Order);
            foreach (var set in sets)
            {
                var reps = RecordCalculator.RepsOf(set);
                var volume = RecordCalculator.VolumeOf(set);
                var held = new List<RecordType>();
                if (set.WeightKg > best.MaxWeightKg)
                {
                    held.Add(RecordType.Weight);
                }

                if (reps > best.MaxReps)
                {
                    held.Add(RecordType.Reps);
                }

                if (volume > best.BestSetVolumeKg)
                {
                    held.Add(RecordType.Volume);
                }

                if (held.Count == 0)
                {
                    continue;
                }

                records[set.Id] = held;
                best = best with
                {
                    MaxWeightKg = Math.Max(best.MaxWeightKg, set.WeightKg),
                    MaxReps = Math.Max(best.MaxReps, reps),
                    BestSetVolumeKg = Math.Max(best.BestSetVolumeKg, volume),
                };
            }
        }

        return records;
    }
}
