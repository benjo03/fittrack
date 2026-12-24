using System.Linq.Expressions;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Services.Progress;

public sealed record ExerciseRecordRow(
    int ExerciseId,
    string ExerciseName,
    string MuscleGroupName,
    string? ImagePath,
    decimal MaxWeightKg,
    int MaxReps,
    decimal BestSetVolumeKg);

// The one definition of a personal record, per exercise: the heaviest weight, the most reps and the best volume
// of a single set, each possibly from a different set. A unilateral set counts with its higher side only.
// Record detection (9.4) builds on this class.
public static class RecordCalculator
{
    // A completed working set with reps. A set marked as a warm-up sets no record.
    public static readonly Expression<Func<WorkoutSet, bool>> Counts = set =>
        set.CompletedAt != null
        && set.SetType != SetType.WarmUp
        && (set.IsUnilateral ? set.RepsLeft > 0 || set.RepsRight > 0 : set.Reps > 0);

    private static readonly Expression<Func<WorkoutSet, int>> BestSideReps = set =>
        set.IsUnilateral
            ? (set.RepsLeft > set.RepsRight ? set.RepsLeft ?? 0 : set.RepsRight ?? 0)
            : set.Reps ?? 0;

    private static readonly Expression<Func<WorkoutSet, decimal>> BestSideVolume = set =>
        set.WeightKg * (set.IsUnilateral
            ? (set.RepsLeft > set.RepsRight ? set.RepsLeft ?? 0 : set.RepsRight ?? 0)
            : set.Reps ?? 0);

    // One GroupBy over the given sets, ordered by exercise name so that it can be paged.
    public static IQueryable<ExerciseRecordRow> PerExercise(IQueryable<WorkoutSet> sets) =>
        sets.Where(Counts)
            .GroupBy(set => new
            {
                set.WorkoutLogExercise.ExerciseId,
                set.WorkoutLogExercise.Exercise.Name,
                MuscleGroupName = set.WorkoutLogExercise.Exercise.MuscleGroup.Name,
                set.WorkoutLogExercise.Exercise.ImagePath,
            })
            .OrderBy(group => group.Key.Name)
            .ThenBy(group => group.Key.ExerciseId)
            .Select(group => new ExerciseRecordRow(
                group.Key.ExerciseId,
                group.Key.Name,
                group.Key.MuscleGroupName,
                group.Key.ImagePath,
                group.Max(set => set.WeightKg),
                group.AsQueryable().Max(BestSideReps),
                group.AsQueryable().Max(BestSideVolume)));
}
