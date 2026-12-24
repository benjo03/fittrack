using System.Linq.Expressions;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Services.Workouts;

// The one definition of training volume: a completed set that is not a warm-up counts weight x reps,
// and a unilateral set weight x (left + right). Every total in the history, the details and the progress
// comes from here.
public static class WorkoutVolume
{
    // An expression, so the database can sum it. A set without reps counts nothing.
    public static readonly Expression<Func<WorkoutSet, decimal>> SetVolume = set =>
        set.CompletedAt != null && set.SetType != SetType.WarmUp
            ? set.WeightKg * (set.IsUnilateral ? (set.RepsLeft ?? 0) + (set.RepsRight ?? 0) : set.Reps ?? 0)
            : 0m;

    private static readonly Func<WorkoutSet, decimal> Compiled = SetVolume.Compile();

    public static decimal Of(WorkoutSet set) => Compiled(set);

    public static decimal Of(IEnumerable<WorkoutSet> sets) => sets.Sum(Compiled);
}
