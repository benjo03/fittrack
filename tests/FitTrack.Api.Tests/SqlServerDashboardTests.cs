using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Dashboard;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Dashboard;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace FitTrack.Api.Tests;

// The in-memory provider translates nothing, so the dashboard aggregates are checked on SQL Server.
public sealed class SqlServerDashboardTests
{
    [SqlServerFact]
    public async Task The_dashboard_aggregates_translate_and_add_up()
    {
        var builder = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(SqlServerFactAttribute.Variable)!)
        {
            InitialCatalog = $"fittrack_verify_{Guid.NewGuid():N}",
        };
        await using var context = new FitTrackDbContext(new DbContextOptionsBuilder<FitTrackDbContext>()
            .UseSqlServer(builder.ConnectionString)
            .Options);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new DashboardService(context, cache);
        try
        {
            await context.Database.MigrateAsync();

            var empty = await service.GetAsync(new DashboardRequest(), CancellationToken.None);
            Assert.Equal(0m, empty.TotalRevenue);
            Assert.Empty(empty.TopTrainers);

            await SeedAsync(context);
            var dashboard = await service.GetAsync(new DashboardRequest { Refresh = true }, CancellationToken.None);

            Assert.Equal(130m, dashboard.TotalRevenue);
            Assert.Equal((1, 1, 1), (dashboard.ActivePlans, dashboard.Trainers, dashboard.Clients));
            Assert.Equal(130m, dashboard.MonthlyRevenue[^1].Revenue);
            Assert.Equal(new TopTrainerResponse("Amar Trener", 130m, 2), Assert.Single(dashboard.TopTrainers));
        }
        finally
        {
            await context.Database.EnsureDeletedAsync();
        }
    }

    private static async Task SeedAsync(FitTrackDbContext context)
    {
        var now = DateTime.UtcNow;
        var trainer = NewUser("trener", "Amar", "Trener", new Role { Name = AppRoles.Trainer }, now);
        var client = NewUser("klijent", "Test", "Klijent", new Role { Name = AppRoles.Client }, now);
        context.TrainerVerifications.Add(new TrainerVerification
        {
            Trainer = trainer,
            Status = TrainerVerificationStatus.Verified,
            SubmittedAt = now,
        });
        var split = new SplitType { Name = "Full body" };
        var purchases = new[]
        {
            (Amount: 100m, Refunded: 0m, Payment: PaymentStatus.Completed, Purchase: ClientPlanStatus.Confirmed),
            (Amount: 50m, Refunded: 20m, Payment: PaymentStatus.Refunded, Purchase: ClientPlanStatus.Cancelled),
            (Amount: 40m, Refunded: 40m, Payment: PaymentStatus.Refunded, Purchase: ClientPlanStatus.Cancelled),
            (Amount: 9m, Refunded: 0m, Payment: PaymentStatus.Failed, Purchase: ClientPlanStatus.Cancelled),
        };
        foreach (var purchase in purchases)
        {
            context.Payments.Add(new Payment
            {
                ClientPlan = new ClientPlan
                {
                    Client = client,
                    Plan = new Plan
                    {
                        Trainer = trainer,
                        Name = $"Plan {purchase.Amount}",
                        SplitType = split,
                        DurationWeeks = 2,
                        Price = purchase.Amount,
                        IsTemplate = true,
                        CreatedAt = now,
                    },
                    Status = purchase.Purchase,
                    CreatedAt = now,
                },
                Amount = purchase.Amount,
                RefundedAmount = purchase.Refunded,
                Currency = "bam",
                Status = purchase.Payment,
                Provider = PaymentProvider.Stripe,
                ExternalPaymentId = $"pi_{Guid.NewGuid():N}",
                CreatedAt = now,
                PaidAt = now,
            });
        }

        await context.SaveChangesAsync();
    }

    private static User NewUser(string username, string firstName, string lastName, Role role, DateTime now) => new()
    {
        Username = username,
        Email = $"{username}@example.test",
        PasswordHash = "x",
        PasswordSalt = "x",
        FirstName = firstName,
        LastName = lastName,
        Role = role,
        IsActive = true,
        CreatedAt = now,
    };
}
