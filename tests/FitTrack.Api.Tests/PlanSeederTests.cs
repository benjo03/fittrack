using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Auth;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Tests;

public sealed class PlanSeederTests
{
    private static async Task SeedAsync(TestApp app)
    {
        await app.WithDbAsync(async context =>
        {
            await RoleSeeder.SeedAsync(context, CancellationToken.None);
            await CatalogSeeder.SeedAsync(context, CancellationToken.None);
            await UserSeeder.SeedAsync(context, new PasswordService(), CancellationToken.None);
            await PlanSeeder.SeedAsync(context, CancellationToken.None);
        });
    }

    [Fact]
    public async Task Seeded_plans_are_published_complete_and_created_only_once()
    {
        await using var app = await TestApp.StartAsync();

        await SeedAsync(app);
        await SeedAsync(app);

        await app.WithDbAsync(async context =>
        {
            var plans = await context.Plans
                .Include(plan => plan.Trainer)
                .Include(plan => plan.Workouts).ThenInclude(workout => workout.Exercises).ThenInclude(item => item.Sets)
                .ToListAsync();

            Assert.Equal(SeedPlans.All.Count, plans.Count);
            Assert.All(plans, plan =>
            {
                Assert.True(plan.IsTemplate);
                Assert.True(plan.IsPublished);
                Assert.NotEmpty(plan.Workouts);
                Assert.All(plan.Workouts, workout => Assert.NotEmpty(workout.Exercises));
                Assert.All(plan.Workouts.SelectMany(workout => workout.Exercises), item => Assert.NotEmpty(item.Sets));
            });
            Assert.Equal(["trainer", "trainer", "trainer2"], plans.OrderBy(plan => plan.Id).Select(plan => plan.Trainer!.Username).ToArray());
            Assert.Contains(plans.SelectMany(plan => plan.Workouts).SelectMany(workout => workout.Exercises).SelectMany(item => item.Sets), set => set.SetType == SetType.WarmUp);
            Assert.Contains(plans.SelectMany(plan => plan.Workouts).SelectMany(workout => workout.Exercises).SelectMany(item => item.Sets), set => set.IsUnilateral);
            var allSets = plans.SelectMany(plan => plan.Workouts).SelectMany(workout => workout.Exercises).SelectMany(item => item.Sets).ToList();
            Assert.Contains(allSets, set => set.TargetRepsMax is not null);
            Assert.Contains(allSets, set => set.TargetRepsMax is null);
            Assert.All(allSets.Where(set => set.TargetRepsMax is not null), set => Assert.True(set.TargetRepsMax >= set.TargetReps));
        });
    }

    [Fact]
    public async Task Plans_are_not_brought_back_after_a_trainer_deleted_them()
    {
        await using var app = await TestApp.StartAsync();
        await SeedAsync(app);
        await app.WithDbAsync(async context =>
        {
            foreach (var plan in await context.Plans.ToListAsync())
            {
                plan.IsDeleted = true;
            }

            await context.SaveChangesAsync();
        });

        await SeedAsync(app);

        await app.WithDbAsync(async context => Assert.Equal(SeedPlans.All.Count, await context.Plans.CountAsync()));
    }
}
