using System.Linq.Expressions;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;

namespace FitTrack.Api.Services.Workouts;

// The one definition of training volume: a completed set that is not a warm-up counts weight x reps.
// Every total in the history list and in the details comes from here. Later set kinds (unilateral, 9.2)
// and warm-up rules (9.5) extend SetVolume only.
public static class WorkoutVolume
{
    // An expression, so the database can sum it. A set without reps counts nothing.
    public static readonly Expression<Func<WorkoutSet, decimal>> SetVolume = set =>
        set.CompletedAt != null && set.SetType != SetType.WarmUp
            ? set.WeightKg * (set.Reps ?? 0)
            : 0m;

    private static readonly Func<WorkoutSet, decimal> Compiled = SetVolume.Compile();

    public static decimal Of(WorkoutSet set) => Compiled(set);

    public static decimal Of(IEnumerable<WorkoutSet> sets) => sets.Sum(Compiled);
}
