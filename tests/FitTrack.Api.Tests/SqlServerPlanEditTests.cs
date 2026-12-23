using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Plans;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Plans;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FitTrack.Api.Tests;

// Runs only when FITTRACK_TEST_SQL_CONNECTION holds a connection string to a disposable SQL Server; otherwise the
// tests are reported as skipped. Each test creates its own database through the real migrations and drops it.
public sealed class SqlServerFactAttribute : FactAttribute
{
    public const string Variable = "FITTRACK_TEST_SQL_CONNECTION";

    public SqlServerFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(Variable)))
        {
            Skip = $"Set {Variable} to a connection string of a disposable SQL Server to run this test.";
        }
    }
}

public sealed class SqlServerPlanEditTests
{
    private static FitTrackDbContext CreateContext(string database, Action<string>? onCommand = null)
    {
        var builder = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(SqlServerFactAttribute.Variable)!)
        {
            InitialCatalog = database,
        };
        var options = new DbContextOptionsBuilder<FitTrackDbContext>().UseSqlServer(builder.ConnectionString);
        if (onCommand is not null)
        {
            options.LogTo(onCommand, [RelationalEventId.CommandExecuted]);
        }

        return new FitTrackDbContext(options.Options);
    }

    [SqlServerFact]
    public async Task A_plan_exercise_can_be_removed_after_a_finished_workout_started_from_it()
    {
        var database = $"fittrack_verify_{Guid.NewGuid():N}";
        await using var context = CreateContext(database);
        try
        {
            await context.Database.MigrateAsync();

            var role = new Role { Name = AppRoles.Client };
            var split = new SplitType { Name = "Push / Pull / Legs" };
            var muscle = new MuscleGroup { Name = "Grudi" };
            var equipment = new EquipmentType { Name = "Šipka" };
            context.AddRange(role, split, muscle, equipment);
            await context.SaveChangesAsync();

            var user = new User
            {
                Username = "klijent",
                Email = "klijent@example.test",
                PasswordHash = "x",
                PasswordSalt = "x",
                FirstName = "Test",
                LastName = "Klijent",
                RoleId = role.Id,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            };
            var exercises = new[] { "Potisak", "Zgib", "Čučanj" }
                .Select(name => new Exercise { Name = name, MuscleGroupId = muscle.Id, EquipmentTypeId = equipment.Id })
                .ToList();
            context.Users.Add(user);
            context.Exercises.AddRange(exercises);
            await context.SaveChangesAsync();

            var plan = new Plan
            {
                Name = "Moj plan",
                SplitTypeId = split.Id,
                OwnerClientId = user.Id,
                CreatedAt = DateTime.UtcNow,
                Workouts =
                [
                    new PlanWorkout
                    {
                        Name = "Dan A",
                        Order = 1,
                        Exercises =
                        [
                            new PlanExercise { ExerciseId = exercises[0].Id, Order = 1, Sets = [new PlanExerciseSet { Order = 1, TargetReps = 8 }] },
                            new PlanExercise { ExerciseId = exercises[1].Id, Order = 2, Sets = [new PlanExerciseSet { Order = 1, TargetReps = 10 }] },
                        ],
                    },
                ],
            };
            context.Plans.Add(plan);
            await context.SaveChangesAsync();

            var planWorkout = plan.Workouts.Single();
            var removedExercise = planWorkout.Exercises.Single(item => item.Order == 2);
            var keptExercise = planWorkout.Exercises.Single(item => item.Order == 1);
            var now = DateTime.UtcNow;
            context.WorkoutLogs.Add(new WorkoutLog
            {
                UserId = user.Id,
                PlanWorkoutId = planWorkout.Id,
                Name = "Dan A",
                Status = WorkoutLogStatus.Completed,
                StartedAt = now.AddHours(-1),
                EndedAt = now,
                CreatedAt = now.AddHours(-1),
                Exercises =
                [
                    new WorkoutLogExercise { ExerciseId = exercises[0].Id, PlanExerciseId = keptExercise.Id, Order = 0 },
                    new WorkoutLogExercise { ExerciseId = exercises[1].Id, PlanExerciseId = removedExercise.Id, Order = 1 },
                ],
            });
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            // The plan edit of an own plan: the second exercise disappears from the request, like in PersonalPlanService.
            var content = new PlanContentSynchronizer(context);
            var tracked = await context.Plans
                .AsSplitQuery()
                .Include(item => item.Workouts).ThenInclude(item => item.Exercises).ThenInclude(item => item.Sets)
                .SingleAsync(item => item.Id == plan.Id);
            var keptCurrent = tracked.Workouts.Single().Exercises.Single(item => item.Id == keptExercise.Id);
            var request = new PlanWorkoutRequest
            {
                Id = planWorkout.Id,
                Name = "Dan A",
                Exercises =
                [
                    new PlanExerciseRequest
                    {
                        Id = keptCurrent.Id,
                        ExerciseId = keptCurrent.ExerciseId,
                        Sets = [new PlanSetRequest { Id = keptCurrent.Sets.Single().Id, SetType = SetType.Normal, TargetReps = 8 }],
                    },
                ],
            };
            await content.SyncWorkoutsAsync(tracked, [request], CancellationToken.None);
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            Assert.Equal(1, await context.PlanExercises.CountAsync(item => item.PlanWorkoutId == planWorkout.Id));
            var logged = await context.WorkoutLogExercises.OrderBy(item => item.Order).ToListAsync();
            Assert.Equal(2, logged.Count);
            Assert.Equal(keptExercise.Id, logged[0].PlanExerciseId);
            Assert.Null(logged[1].PlanExerciseId);
            Assert.Equal(exercises[1].Id, logged[1].ExerciseId);
        }
        finally
        {
            await context.Database.EnsureDeletedAsync();
        }
    }

    [SqlServerFact]
    public async Task Replaced_rows_of_an_own_plan_are_unlinked_from_the_active_workout_with_one_query()
    {
        var database = $"fittrack_verify_{Guid.NewGuid():N}";
        var commands = new List<string>();
        await using var context = CreateContext(database, commands.Add);
        try
        {
            await context.Database.MigrateAsync();

            var split = new SplitType { Name = "Full body" };
            var muscle = new MuscleGroup { Name = "Grudi" };
            var equipment = new EquipmentType { Name = "Šipka" };
            var user = new User
            {
                Username = "klijent",
                Email = "klijent@example.test",
                PasswordHash = "x",
                PasswordSalt = "x",
                FirstName = "Test",
                LastName = "Klijent",
                Role = new Role { Name = AppRoles.Client },
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            };
            context.AddRange(split, muscle, equipment, user);
            await context.SaveChangesAsync();
            var exercises = new[] { "Potisak", "Zgib", "Čučanj", "Veslanje" }
                .Select(name => new Exercise { Name = name, MuscleGroupId = muscle.Id, EquipmentTypeId = equipment.Id })
                .ToList();
            context.Exercises.AddRange(exercises);
            await context.SaveChangesAsync();

            var rows = exercises.Take(2)
                .Select((exercise, index) => new PlanExercise
                {
                    ExerciseId = exercise.Id,
                    Order = index + 1,
                    Sets = [new PlanExerciseSet { Order = 1, TargetReps = 8 }],
                })
                .ToList();
            var workout = new PlanWorkout { Name = "Dan A", Order = 1, Exercises = rows };
            var plan = new Plan
            {
                Name = "Moj plan",
                SplitTypeId = split.Id,
                OwnerClientId = user.Id,
                CreatedAt = DateTime.UtcNow,
                Workouts = [workout],
            };
            context.Plans.Add(plan);
            await context.SaveChangesAsync();
            context.WorkoutLogs.Add(new WorkoutLog
            {
                UserId = user.Id,
                PlanWorkoutId = workout.Id,
                Name = "Dan A",
                Status = WorkoutLogStatus.InProgress,
                StartedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                Exercises = rows
                    .Select((row, index) => new WorkoutLogExercise { ExerciseId = row.ExerciseId, PlanExerciseId = row.Id, Order = index })
                    .ToList(),
            });
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            var tracked = await context.Plans
                .AsSplitQuery()
                .Include(item => item.Workouts).ThenInclude(item => item.Exercises).ThenInclude(item => item.Sets)
                .SingleAsync(item => item.Id == plan.Id);
            var request = new PlanWorkoutRequest
            {
                Id = workout.Id,
                Name = "Dan A",
                Exercises = tracked.Workouts.Single().Exercises
                    .OrderBy(item => item.Order)
                    .Select(item => new PlanExerciseRequest
                    {
                        Id = item.Id,
                        ExerciseId = exercises[item.Order + 1].Id,
                        Sets = [new PlanSetRequest { Id = item.Sets.Single().Id, SetType = SetType.Normal, TargetReps = 8 }],
                    })
                    .ToList(),
            };
            commands.Clear();
            await new PlanContentSynchronizer(context).SyncWorkoutsAsync(tracked, [request], CancellationToken.None);
            var query = Assert.Single(commands);
            await context.SaveChangesAsync();
            context.ChangeTracker.Clear();

            Assert.Contains("[WorkoutLogExercises]", query);
            var logged = await context.WorkoutLogExercises.OrderBy(item => item.Order).ToListAsync();
            Assert.All(logged, row => Assert.Null(row.PlanExerciseId));
            Assert.Equal([exercises[0].Id, exercises[1].Id], logged.Select(row => row.ExerciseId));
        }
        finally
        {
            await context.Database.EnsureDeletedAsync();
        }
    }
}
