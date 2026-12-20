using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Data.Seeding;

public static class PlanSeeder
{
    // Fills an empty plan table only, so plans the trainers changed or deleted are not brought back at the next start.
    // A plan whose trainer, split type or exercise is missing is skipped.
    public static async Task SeedAsync(FitTrackDbContext context, CancellationToken cancellationToken)
    {
        if (await context.Plans.AnyAsync(cancellationToken))
        {
            return;
        }

        var usernames = SeedPlans.All.Select(plan => plan.TrainerUsername).Distinct().ToList();
        var trainers = await context.Users
            .Where(user => usernames.Contains(user.Username))
            .ToDictionaryAsync(user => user.Username, cancellationToken);
        var splitTypes = await context.SplitTypes.ToDictionaryAsync(item => item.Name, cancellationToken);
        var exercisesByName = await context.Exercises
            .Where(exercise => !exercise.IsCustom && !exercise.IsDeleted)
            .ToDictionaryAsync(exercise => exercise.Name, cancellationToken);
        var namesByKey = SeedCatalog.Exercises.ToDictionary(exercise => exercise.ImageKey, exercise => exercise.Name);
        var now = DateTime.UtcNow;

        foreach (var seed in SeedPlans.All)
        {
            var exerciseKeys = seed.Workouts.SelectMany(workout => workout.Exercises).Select(item => item.ImageKey).Distinct();
            if (!trainers.TryGetValue(seed.TrainerUsername, out var trainer)
                || !splitTypes.TryGetValue(seed.SplitType, out var splitType)
                || exerciseKeys.Any(key => !exercisesByName.ContainsKey(namesByKey[key])))
            {
                continue;
            }

            context.Plans.Add(new Plan
            {
                Trainer = trainer,
                Name = seed.Name,
                Description = seed.Description,
                SplitType = splitType,
                DurationWeeks = seed.DurationWeeks,
                Price = seed.Price,
                IsTemplate = true,
                IsPublished = true,
                CreatedAt = now,
                Workouts = seed.Workouts
                    .Select((workout, workoutIndex) => new PlanWorkout
                    {
                        Name = workout.Name,
                        Order = workoutIndex + 1,
                        Exercises = workout.Exercises
                            .Select((item, itemIndex) => new PlanExercise
                            {
                                Exercise = exercisesByName[namesByKey[item.ImageKey]],
                                Order = itemIndex + 1,
                                Sets = BuildSets(item),
                            })
                            .ToList(),
                    })
                    .ToList(),
            });
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static List<PlanExerciseSet> BuildSets(SeedPlanExercise item)
    {
        var sets = new List<PlanExerciseSet>();
        if (item.WarmUp)
        {
            sets.Add(new PlanExerciseSet { SetType = SetType.WarmUp, TargetReps = SeedPlans.WarmUpReps, IsUnilateral = item.IsUnilateral });
        }

        sets.AddRange(Enumerable.Range(0, item.Sets).Select(_ => new PlanExerciseSet
        {
            SetType = SetType.Normal,
            TargetReps = item.Reps,
            TargetRepsMax = item.RepsMax,
            TargetRir = item.Rir,
            IsUnilateral = item.IsUnilateral,
        }));

        for (var index = 0; index < sets.Count; index++)
        {
            sets[index].Order = index + 1;
        }

        return sets;
    }
}
