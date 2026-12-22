using System.Data.Common;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Progress;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Progress;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FitTrack.Api.Tests;

// The in-memory provider translates nothing, so the progress queries are checked on SQL Server.
public sealed class SqlServerProgressTests
{
    [SqlServerFact]
    public async Task Every_progress_query_translates_and_runs_without_a_query_per_row()
    {
        var builder = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(SqlServerFactAttribute.Variable)!)
        {
            InitialCatalog = $"fittrack_verify_{Guid.NewGuid():N}",
        };
        var commands = new CommandRecorder();
        await using var context = new FitTrackDbContext(new DbContextOptionsBuilder<FitTrackDbContext>()
            .UseSqlServer(builder.ConnectionString)
            .AddInterceptors(commands)
            .Options);
        try
        {
            await context.Database.MigrateAsync();
            var user = await SeedAsync(context);
            var service = new ProgressService(context, new FixedUser(user.Id));

            commands.Sql.Clear();
            var weight = await service.WeightAsync(new ProgressRangeRequest(), CancellationToken.None);
            // One query for the series, one for the target of the current goal.
            Assert.Equal(2, commands.Sql.Count);
            Assert.Contains("GROUP BY", commands.Sql[0]);
            Assert.Equal(82m, Assert.Single(weight.Points).WeightKg);
            Assert.Equal(75m, weight.TargetWeightKg);

            commands.Sql.Clear();
            var volume = await service.VolumeAsync(new ProgressRangeRequest { Weeks = 4 }, CancellationToken.None);
            Assert.Contains("GROUP BY", Assert.Single(commands.Sql));
            var group = Assert.Single(volume.Weeks.SelectMany(week => week.MuscleGroups));
            Assert.Equal(2 * 600m, group.VolumeKg);

            commands.Sql.Clear();
            var records = await service.RecordsAsync(new PagedRequest(), CancellationToken.None);
            Assert.Equal(2, commands.Sql.Count);
            Assert.Contains("GROUP BY", commands.Sql[1]);
            Assert.Equal(1, records.TotalCount);
            var record = Assert.Single(records.Items);
            Assert.Equal((60m, 10, 600m), (record.MaxWeightKg, record.MaxReps, record.BestSetVolumeKg));
        }
        finally
        {
            await context.Database.EnsureDeletedAsync();
        }
    }

    private static async Task<User> SeedAsync(FitTrackDbContext context)
    {
        var now = DateTime.UtcNow;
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
            CreatedAt = now,
        };
        var exercise = new Exercise
        {
            Name = "Potisak",
            MuscleGroup = new MuscleGroup { Name = "Grudi" },
            EquipmentType = new EquipmentType { Name = "Šipka" },
        };
        context.HealthLogs.Add(new HealthLog { User = user, Date = DateOnly.FromDateTime(now), WeightKg = 82m, CaloriesKcal = 2400 });
        context.UserGoals.Add(new UserGoal
        {
            User = user,
            GoalType = GoalType.Lose,
            IsCurrent = true,
            CreatedAt = now,
            TargetWeightKg = 75m,
            TargetDate = DateOnly.FromDateTime(now).AddDays(60),
        });
        context.WorkoutLogs.Add(new WorkoutLog
        {
            User = user,
            Name = "Trening",
            Status = WorkoutLogStatus.Completed,
            StartedAt = now,
            EndedAt = now,
            CreatedAt = now,
            Exercises =
            [
                new WorkoutLogExercise
                {
                    Exercise = exercise,
                    Sets =
                    [
                        new WorkoutSet { Order = 0, WeightKg = 60m, Reps = 10, CompletedAt = now },
                        new WorkoutSet { Order = 1, WeightKg = 60m, Reps = 10, CompletedAt = now },
                        new WorkoutSet { Order = 2, WeightKg = 90m, Reps = 30, SetType = SetType.WarmUp, CompletedAt = now },
                    ],
                },
            ],
        });
        await context.SaveChangesAsync();
        return user;
    }

    private sealed class CommandRecorder : DbCommandInterceptor
    {
        public List<string> Sql { get; } = [];

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            Sql.Add(command.CommandText);
            return ValueTask.FromResult(result);
        }
    }

    private sealed class FixedUser(int userId) : ICurrentUserService
    {
        public bool IsAuthenticated => true;

        public int UserId => userId;

        public string? Role => AppRoles.Client;

        public bool IsInRole(string role) => role == AppRoles.Client;
    }
}
