using FitTrack.Api.Constants;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Workouts;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Data.Seeding;

// Demo workouts of the main client, so that the progress charts have something to show.
public static class WorkoutHistorySeeder
{
    // An account with fewer finished workouts than this gets the demo history.
    public const int MinCompletedWorkouts = 10;
    public const int Weeks = 5;

    private const int StartHourUtc = 17;
    private const int DurationMinutes = 60;
    private const int SetsPerExercise = 3;
    private const int Reps = 8;
    private const decimal WarmUpShare = 0.5m;

    private sealed record DemoExercise(
        string ImageKey,
        decimal StartWeightKg,
        decimal WeeklyStepKg,
        bool HasWarmUp = false,
        bool IsUnilateral = false);

    private sealed record DemoWorkout(string Name, int DaysIntoWeek, DemoExercise[] Exercises);

    private static readonly DemoWorkout[] Week =
    [
        new("Grudi i triceps", 0,
        [
            new("barbell-bench-press", 60m, 2.5m, HasWarmUp: true),
            new("dumbbell-bench-press", 22m, 1m),
            new("lying-ez-bar-press", 25m, 1.25m),
            new("dumbbell-side-bend", 14m, 1m, IsUnilateral: true),
        ]),
        new("Leđa i biceps", 2,
        [
            new("deadlift", 90m, 5m, HasWarmUp: true),
            new("barbell-row", 50m, 2.5m),
            new("barbell-curl", 25m, 1.25m),
            new("one-arm-dumbbell-row", 24m, 1m, IsUnilateral: true),
        ]),
        new("Noge i ramena", 4,
        [
            new("barbell-squat", 70m, 5m, HasWarmUp: true),
            new("leg-press", 120m, 10m),
            new("seated-dumbbell-press", 16m, 1m),
            new("bulgarian-split-squat", 12m, 1m, IsUnilateral: true),
        ]),
    ];

    // The last workout is yesterday, so seeded data never looks older than the account.
    public static async Task SeedAsync(FitTrackDbContext context, CancellationToken cancellationToken)
    {
        var client = await context.Users
            .Where(user => user.Username == HealthLogSeeder.Username)
            .Select(user => new { user.Id })
            .SingleOrDefaultAsync(cancellationToken);
        if (client is null
            || await context.WorkoutLogs.CountAsync(
                log => log.UserId == client.Id && log.Status == WorkoutLogStatus.Completed,
                cancellationToken) >= MinCompletedWorkouts)
        {
            return;
        }

        var names = Week
            .SelectMany(workout => workout.Exercises)
            .Select(exercise => NameOf(exercise))
            .ToList();
        // An exercise that the admin renamed or deleted is left out of the demo workouts.
        var ids = await context.Exercises
            .Where(exercise => !exercise.IsCustom && !exercise.IsDeleted && names.Contains(exercise.Name))
            .ToDictionaryAsync(exercise => exercise.Name, exercise => exercise.Id, cancellationToken);

        // Seeded whole or not at all: a partial history could stay below the threshold and grow on every start.
        if (Week.Any(workout => !workout.Exercises.Any(exercise => ids.ContainsKey(NameOf(exercise)))))
        {
            return;
        }

        var stateMachine = new WorkoutStateMachine(context);
        var yesterday = DateTime.UtcNow.Date.AddDays(-1);
        var firstDay = yesterday.AddDays(-((Weeks - 1) * ProgressLimits.DaysPerWeek + Week[^1].DaysIntoWeek));
        for (var week = 0; week < Weeks; week++)
        {
            foreach (var workout in Week)
            {
                var startedAt = DateTime.SpecifyKind(
                    firstDay.AddDays(week * ProgressLimits.DaysPerWeek + workout.DaysIntoWeek).AddHours(StartHourUtc), DateTimeKind.Utc);
                var endedAt = startedAt.AddMinutes(DurationMinutes);
                var log = new WorkoutLog
                {
                    UserId = client.Id,
                    Name = workout.Name,
                    Status = WorkoutLogStatus.InProgress,
                    StartedAt = startedAt,
                    CreatedAt = startedAt,
                };
                foreach (var exercise in workout.Exercises)
                {
                    var name = NameOf(exercise);
                    if (ids.TryGetValue(name, out var exerciseId))
                    {
                        log.Exercises.Add(new WorkoutLogExercise
                        {
                            ExerciseId = exerciseId,
                            Order = log.Exercises.Count,
                            Sets = Sets(exercise, week, startedAt),
                        });
                    }
                }

                context.WorkoutLogs.Add(log);
                stateMachine.Apply(log, WorkoutLogStatus.Completed, client.Id, endedAt, endedAt, endedAt);
            }
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static string NameOf(DemoExercise exercise) =>
        SeedCatalog.Exercises.Single(seed => seed.ImageKey == exercise.ImageKey).Name;

    private static List<WorkoutSet> Sets(DemoExercise exercise, int week, DateTime startedAt)
    {
        var weight = exercise.StartWeightKg + week * exercise.WeeklyStepKg;
        List<SetType> types = exercise.HasWarmUp ? [SetType.WarmUp] : [];
        types.AddRange(Enumerable.Repeat(SetType.Normal, SetsPerExercise));

        return types
            .Select((type, order) => new WorkoutSet
            {
                Order = order,
                SetType = type,
                WeightKg = type == SetType.WarmUp ? weight * WarmUpShare : weight,
                Reps = exercise.IsUnilateral ? null : Reps,
                IsUnilateral = exercise.IsUnilateral,
                RepsLeft = exercise.IsUnilateral ? Reps : null,
                // One rep less on the right, so that the two sides can be told apart.
                RepsRight = exercise.IsUnilateral ? Reps - 1 : null,
                CompletedAt = startedAt.AddMinutes(order + 1),
            })
            .ToList();
    }
}
