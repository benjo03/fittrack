using System.Data.Common;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Progress;
using FitTrack.Api.Dtos.Workouts;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Options;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Notifications;
using FitTrack.Api.Services.Progress;
using FitTrack.Api.Services.Workouts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

namespace FitTrack.Api.Tests;

// The unilateral volume and record expressions must translate to SQL, so they are checked on SQL Server.
public sealed class SqlServerUnilateralTests
{
    [SqlServerFact]
    public async Task Volume_and_records_of_normal_unilateral_and_mixed_sets_are_computed_by_sql_server()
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
            var (userId, normalId, unilateralId, mixedId) = await SeedAsync(context);
            var user = new FixedUser(userId);
            var workouts = new WorkoutService(
                context,
                user,
                new WorkoutStateMachine(context),
                new NotificationService(context, user, new RecordingPusher(), NullLogger<NotificationService>.Instance),
                Microsoft.Extensions.Options.Options.Create(new BusinessRulesOptions { WorkoutForgottenThresholdMinutes = 180 }),
                NullLogger<WorkoutService>.Instance);
            var progress = new ProgressService(context, user);

            commands.Sql.Clear();
            var history = await workouts.HistoryAsync(new PagedRequest(), new WorkoutHistoryFilter(), CancellationToken.None);
            // The sum of both sides is part of the SQL: nothing is added up in the app.
            Assert.Contains(commands.Sql, sql => sql.Contains("SUM(") && sql.Contains("[RepsLeft]") && sql.Contains("[RepsRight]"));
            var volumes = history.Items.ToDictionary(item => item.Id, item => item.VolumeKg);
            Assert.Equal(200m, volumes[normalId]);
            Assert.Equal(300m, volumes[unilateralId]);
            Assert.Equal(500m, volumes[mixedId]);

            foreach (var (id, expected) in new[] { (normalId, 200m), (unilateralId, 300m), (mixedId, 500m) })
            {
                Assert.Equal(expected, (await workouts.GetAsync(id, CancellationToken.None)).VolumeKg);
            }

            commands.Sql.Clear();
            var weekly = await progress.VolumeAsync(new ProgressRangeRequest { Weeks = 4 }, CancellationToken.None);
            Assert.Contains("[RepsLeft]", Assert.Single(commands.Sql));
            Assert.Equal(1000m, Assert.Single(weekly.Weeks.SelectMany(week => week.MuscleGroups)).VolumeKg);

            var record = Assert.Single((await progress.RecordsAsync(new PagedRequest(), CancellationToken.None)).Items);
            // The most reps and the best set come from one side: 10 normal reps beat the higher side 8.
            Assert.Equal((20m, 10, 200m), (record.MaxWeightKg, record.MaxReps, record.BestSetVolumeKg));
        }
        finally
        {
            await context.Database.EnsureDeletedAsync();
        }
    }

    private static async Task<(int UserId, int NormalId, int UnilateralId, int MixedId)> SeedAsync(FitTrackDbContext context)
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
            Name = "Veslanje",
            MuscleGroup = new MuscleGroup { Name = "Leđa" },
            EquipmentType = new EquipmentType { Name = "Bučice" },
        };

        WorkoutSet Normal() => new() { WeightKg = 20m, Reps = 10, CompletedAt = now };
        WorkoutSet Unilateral() => new() { WeightKg = 20m, IsUnilateral = true, RepsLeft = 8, RepsRight = 7, CompletedAt = now };

        WorkoutLog Log(params WorkoutSet[] sets)
        {
            for (var order = 0; order < sets.Length; order++)
            {
                sets[order].Order = order;
            }

            return new WorkoutLog
            {
                User = user,
                Name = "Trening",
                Status = WorkoutLogStatus.Completed,
                StartedAt = now,
                EndedAt = now,
                CreatedAt = now,
                Exercises = [new WorkoutLogExercise { Exercise = exercise, Sets = sets.ToList() }],
            };
        }

        var normal = Log(Normal());
        var unilateral = Log(Unilateral());
        var mixed = Log(Normal(), Unilateral());
        context.WorkoutLogs.AddRange(normal, unilateral, mixed);
        await context.SaveChangesAsync();
        return (user.Id, normal.Id, unilateral.Id, mixed.Id);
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
