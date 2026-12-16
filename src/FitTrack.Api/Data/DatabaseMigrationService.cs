using System.Data.Common;
using FitTrack.Api.Constants;
using FitTrack.Api.Data.Seeding;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Data;

// Applies pending migrations and seeds the database before the API starts serving requests. SQL Server can still be
// starting when the container comes up, so connection failures are retried a limited number of times.
public sealed class DatabaseMigrationService(
    IServiceScopeFactory scopeFactory,
    ILogger<DatabaseMigrationService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var context = scope.ServiceProvider.GetRequiredService<FitTrackDbContext>();
                await context.Database.MigrateAsync(cancellationToken);
                await scope.ServiceProvider.GetRequiredService<DatabaseSeeder>().SeedAsync(cancellationToken);
                logger.LogInformation("Database migrations applied after {Attempt} attempt(s)", attempt);
                return;
            }
            catch (Exception exception) when (IsDatabaseFailure(exception) && attempt < DatabaseStartupConstants.MaxMigrationAttempts)
            {
                logger.LogWarning(
                    exception,
                    "Database migration attempt {Attempt} of {MaxAttempts} failed, retrying in {DelaySeconds} s",
                    attempt,
                    DatabaseStartupConstants.MaxMigrationAttempts,
                    DatabaseStartupConstants.MigrationRetryDelaySeconds);
                await Task.Delay(TimeSpan.FromSeconds(DatabaseStartupConstants.MigrationRetryDelaySeconds), cancellationToken);
            }
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    // EF wraps a failed connection in an InvalidOperationException, so the database error can be the inner exception.
    private static bool IsDatabaseFailure(Exception exception) =>
        exception is DbException || exception.InnerException is DbException;
}
