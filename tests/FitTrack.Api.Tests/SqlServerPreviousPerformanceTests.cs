using System.Data.Common;
using FitTrack.Api.Data;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Auth;
using FitTrack.Api.Services.Workouts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FitTrack.Api.Tests;

// The query must translate to one SQL statement and the seeded sets must pass the real check constraint.
public sealed class SqlServerPreviousPerformanceTests
{
    [SqlServerFact]
    public async Task Seeded_history_is_accepted_and_read_back_with_one_command_for_all_exercises()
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
            await RoleSeeder.SeedAsync(context, CancellationToken.None);
            await CatalogSeeder.SeedAsync(context, CancellationToken.None);
            await UserSeeder.SeedAsync(context, new PasswordService(), CancellationToken.None);
            await WorkoutHistorySeeder.SeedAsync(context, CancellationToken.None);
            var userId = (await context.Users.SingleAsync(user => user.Username == HealthLogSeeder.Username)).Id;
            var exerciseIds = await context.WorkoutLogExercises.Select(item => item.ExerciseId).Distinct().ToListAsync();
            Assert.Equal(12, exerciseIds.Count);

            commands.Sql.Clear();
            var rows = await PreviousPerformance.Query(context, userId, exerciseIds).ToListAsync();
            Assert.Single(commands.Sql);

            // Three workouts of each exercise out of the five seeded weeks.
            Assert.All(rows.GroupBy(row => row.ExerciseId), group => Assert.Equal(3, group.Select(row => row.WorkoutLogId).Distinct().Count()));
            var previous = PreviousPerformance.Summarize(rows);
            Assert.Equal(12, previous.Count);
            Assert.Contains(previous.Values, value => value.Sets.Any(set => set.SetType == SetType.WarmUp));
            Assert.Contains(previous.Values, value => value.Sets.All(set => set.IsUnilateral && set.RepsLeft > 0 && set.RepsRight > 0));
            Assert.All(previous.Values, value => Assert.True(value.MinUsualWeightKg < value.MaxUsualWeightKg));
        }
        finally
        {
            await context.Database.EnsureDeletedAsync();
        }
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
}
