using FitTrack.Api.Data;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Auth;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Tests;

public sealed class WorkoutHistorySeederTests
{
    private static async Task<TestApp> StartAsync()
    {
        var app = await TestApp.StartAsync();
        await app.WithDbAsync(async context =>
        {
            await RoleSeeder.SeedAsync(context, CancellationToken.None);
            await CatalogSeeder.SeedAsync(context, CancellationToken.None);
            await UserSeeder.SeedAsync(context, new PasswordService(), CancellationToken.None);
        });
        return app;
    }

    private static Task SeedAsync(TestApp app) =>
        app.WithDbAsync(context => WorkoutHistorySeeder.SeedAsync(context, CancellationToken.None));

    private static async Task<int> ClientIdAsync(FitTrackDbContext context) =>
        (await context.Users.SingleAsync(user => user.Username == HealthLogSeeder.Username)).Id;

    private static Task AddWorkoutsAsync(TestApp app, int count, WorkoutLogStatus status) =>
        app.WithDbAsync(async context =>
        {
            var clientId = await ClientIdAsync(context);
            var start = DateTime.UtcNow.AddDays(-100);
            context.WorkoutLogs.AddRange(Enumerable.Range(0, count).Select(index => new WorkoutLog
            {
                UserId = clientId,
                Name = "Vlastiti",
                Status = status,
                StartedAt = start.AddDays(index),
                EndedAt = start.AddDays(index).AddHours(1),
                CreatedAt = start.AddDays(index),
            }));
            await context.SaveChangesAsync();
        });

    private static async Task<int> CountAsync(TestApp app)
    {
        var count = 0;
        await app.WithDbAsync(async context => count = await context.WorkoutLogs.CountAsync());
        return count;
    }

    [Fact]
    public async Task Seeds_completed_workouts_ending_yesterday_with_audit_rows_once()
    {
        await using var app = await StartAsync();

        await SeedAsync(app);
        await SeedAsync(app);

        await app.WithDbAsync(async context =>
        {
            var clientId = await ClientIdAsync(context);
            var logs = await context.WorkoutLogs.Include(log => log.Exercises).ThenInclude(exercise => exercise.Sets).ToListAsync();
            Assert.Equal(15, logs.Count);
            Assert.All(logs, log =>
            {
                Assert.Equal(clientId, log.UserId);
                Assert.Equal(WorkoutLogStatus.Completed, log.Status);
                Assert.Equal(4, log.Exercises.Count);
                Assert.All(log.Exercises.SelectMany(exercise => exercise.Sets), set => Assert.NotNull(set.CompletedAt));
                Assert.Single(log.Exercises.SelectMany(exercise => exercise.Sets), set => set.SetType == SetType.WarmUp);
                Assert.Single(log.Exercises, exercise => exercise.Sets.All(set => set.IsUnilateral));
            });
            // The rule of CK_WorkoutSets_Unilateral, which this in-memory database does not enforce itself.
            Assert.All(
                logs.SelectMany(log => log.Exercises).SelectMany(exercise => exercise.Sets),
                set => Assert.True(set.IsUnilateral
                    ? set.Reps == null && set.RepsLeft >= 1 && set.RepsRight >= 1
                    : set.Reps >= 1 && set.RepsLeft == null && set.RepsRight == null));
            Assert.Equal(DateTime.UtcNow.Date.AddDays(-1), logs.Max(log => log.StartedAt).Date);

            var changes = await context.WorkoutLogStatusChanges.ToListAsync();
            Assert.Equal(15, changes.Count);
            Assert.All(changes, change =>
            {
                Assert.Equal(WorkoutLogStatus.InProgress, change.FromStatus);
                Assert.Equal(WorkoutLogStatus.Completed, change.ToStatus);
                Assert.Equal(clientId, change.ChangedById);
            });
        });
    }

    [Theory]
    [InlineData(9, 0, 24)]
    [InlineData(10, 0, 10)]
    [InlineData(0, 12, 27)]
    public async Task Seeds_only_below_ten_completed_workouts(int completed, int discarded, int expected)
    {
        await using var app = await StartAsync();
        await AddWorkoutsAsync(app, completed, WorkoutLogStatus.Completed);
        await AddWorkoutsAsync(app, discarded, WorkoutLogStatus.Discarded);

        await SeedAsync(app);
        await SeedAsync(app);

        Assert.Equal(expected, await CountAsync(app));
    }

    [Fact]
    public async Task Seeds_nothing_when_a_demo_workout_has_no_exercise_left()
    {
        await using var app = await StartAsync();
        await app.WithDbAsync(async context =>
        {
            var legDay = new[] { "barbell-squat", "leg-press", "seated-dumbbell-press", "bulgarian-split-squat" };
            var names = SeedCatalog.Exercises.Where(seed => legDay.Contains(seed.ImageKey)).Select(seed => seed.Name).ToList();
            foreach (var exercise in await context.Exercises.Where(exercise => names.Contains(exercise.Name)).ToListAsync())
            {
                exercise.IsDeleted = true;
            }

            await context.SaveChangesAsync();
        });

        await SeedAsync(app);

        Assert.Equal(0, await CountAsync(app));
    }
}
