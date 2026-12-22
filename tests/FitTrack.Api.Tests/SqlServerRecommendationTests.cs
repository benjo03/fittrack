using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Options;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Recommender;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MsOptions = Microsoft.Extensions.Options.Options;

namespace FitTrack.Api.Tests;

// The lock around "compare then insert" exists only on SQL Server, see SqlServerFactAttribute.
public sealed class SqlServerRecommendationTests
{
    private const int ParallelReads = 12;

    private static FitTrackDbContext CreateContext(string database)
    {
        var builder = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(SqlServerFactAttribute.Variable)!)
        {
            InitialCatalog = database,
        };
        return new FitTrackDbContext(new DbContextOptionsBuilder<FitTrackDbContext>().UseSqlServer(builder.ConnectionString).Options);
    }

    [SqlServerFact]
    public async Task Parallel_first_reads_store_one_row()
    {
        var database = $"fittrack_verify_{Guid.NewGuid():N}";
        await using var context = CreateContext(database);
        try
        {
            await context.Database.MigrateAsync();
            var user = new User
            {
                Username = "klijent",
                Email = "klijent@example.test",
                PasswordHash = "x",
                PasswordSalt = "x",
                FirstName = "Test",
                LastName = "Klijent",
                Role = new Role { Name = AppRoles.Client },
                Gender = Gender.Male,
                DateOfBirth = new DateOnly(1995, 1, 1),
                HeightCm = 180,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            };
            context.HealthLogs.Add(new HealthLog
            {
                User = user,
                Date = DateOnly.FromDateTime(DateTime.UtcNow),
                WeightKg = 82m,
                CaloriesKcal = 2400,
            });
            await context.SaveChangesAsync();
            var settings = MsOptions.Create(new RecommenderOptions { Phase2MinDays = 14, WindowDays = 30 });
            var start = new TaskCompletionSource();

            async Task ReadAsync()
            {
                await using var own = CreateContext(database);
                await own.Database.OpenConnectionAsync();
                await start.Task;
                // One entry is phase 1, so the model is never asked.
                var service = new RecommendationService(
                    own, new FixedUser(user.Id), null!, settings, NullLogger<RecommendationService>.Instance);
                await service.GetCurrentAsync(CancellationToken.None);
            }

            var reads = Enumerable.Range(0, ParallelReads).Select(_ => ReadAsync()).ToList();
            start.SetResult();
            await Task.WhenAll(reads);

            Assert.Equal(1, await context.CalorieRecommendations.CountAsync());
        }
        finally
        {
            await context.Database.EnsureDeletedAsync();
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
