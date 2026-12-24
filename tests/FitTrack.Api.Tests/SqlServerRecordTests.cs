using System.Data.Common;
using FitTrack.Api.Data;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Services.Auth;
using FitTrack.Api.Services.Workouts;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace FitTrack.Api.Tests;

// The record baseline must translate to one SQL statement, also with the "started before" filter.
public sealed class SqlServerRecordTests
{
    [SqlServerFact]
    public async Task The_baseline_of_all_exercises_is_read_with_one_command()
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
            var newest = await context.WorkoutLogs.AsNoTracking()
                .Include(log => log.Exercises)
                .OrderByDescending(log => log.StartedAt)
                .FirstAsync();
            var exerciseIds = newest.Exercises.Select(item => item.ExerciseId).ToList();
            Assert.True(exerciseIds.Count > 1);

            commands.Sql.Clear();
            var bests = await PersonalRecords.Baselines(context, newest, exerciseIds).ToListAsync();

            var sql = Assert.Single(commands.Sql);
            Assert.Contains("GROUP BY", sql);
            Assert.Equal(exerciseIds.Count, bests.Count);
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
