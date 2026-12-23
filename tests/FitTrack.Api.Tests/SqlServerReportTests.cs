using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Dtos.Common;
using FitTrack.Api.Dtos.Dashboard;
using FitTrack.Api.Dtos.Reports;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Dashboard;
using FitTrack.Api.Services.Reports;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace FitTrack.Api.Tests;

// The in-memory provider translates nothing, so the report queries are checked on SQL Server.
public sealed class SqlServerReportTests
{
    [SqlServerFact]
    public async Task Both_report_queries_translate_and_revenue_matches_the_dashboard()
    {
        var builder = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable(SqlServerFactAttribute.Variable)!)
        {
            InitialCatalog = $"fittrack_verify_{Guid.NewGuid():N}",
        };
        await using var context = new FitTrackDbContext(new DbContextOptionsBuilder<FitTrackDbContext>()
            .UseSqlServer(builder.ConnectionString)
            .Options);
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var reports = new ReportService(context);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var from = today.AddMonths(-1);
        var revenueRequest = new RevenueReportRequest { From = from, To = today };
        var activityRequest = new UserActivityReportRequest { From = from, To = today, Search = "klij" };
        try
        {
            await context.Database.MigrateAsync();

            var empty = await reports.GetRevenueAsync(new PagedRequest(), revenueRequest, CancellationToken.None);
            Assert.Equal((0m, 0, 0), (empty.TotalRevenue, empty.TotalSoldPlans, empty.Rows.TotalCount));

            var trainerId = await SeedAsync(context, today);

            var revenue = await reports.GetRevenueAsync(
                new PagedRequest(),
                new RevenueReportRequest { From = from, To = today, TrainerId = trainerId },
                CancellationToken.None);
            var row = Assert.Single(revenue.Rows.Items);
            Assert.Equal(("Amar Trener", 130m, 2), (row.TrainerName, row.Revenue, row.SoldPlans));
            Assert.Equal(1, revenue.Rows.TotalCount);
            var dashboard = await new DashboardService(context, cache)
                .GetAsync(new DashboardRequest(), CancellationToken.None);
            Assert.Equal(dashboard.TotalRevenue, revenue.TotalRevenue);

            var activity = await reports.GetUserActivityAsync(
                new PagedRequest(), activityRequest, CancellationToken.None);
            Assert.Equal(
                new UserActivityRowResponse("Test Klijent", "klijent", true, 1, 1, 1),
                Assert.Single(activity.Rows.Items));
            Assert.Equal(
                (1, 1, 1),
                (activity.TotalCompletedWorkouts, activity.TotalHealthLogs, activity.TotalPlansInPeriod));
        }
        finally
        {
            await context.Database.EnsureDeletedAsync();
        }
    }

    private static async Task<int> SeedAsync(FitTrackDbContext context, DateOnly today)
    {
        var now = DateTime.UtcNow;
        var trainer = NewUser("trener", "Amar", "Trener", new Role { Name = AppRoles.Trainer }, now);
        var client = NewUser("klijent", "Test", "Klijent", new Role { Name = AppRoles.Client }, now);
        var split = new SplitType { Name = "Full body" };
        var purchases = new[]
        {
            (Amount: 100m, Refunded: 0m, Payment: PaymentStatus.Completed, Purchase: ClientPlanStatus.Confirmed),
            (Amount: 50m, Refunded: 20m, Payment: PaymentStatus.Refunded, Purchase: ClientPlanStatus.Cancelled),
            (Amount: 40m, Refunded: 40m, Payment: PaymentStatus.Refunded, Purchase: ClientPlanStatus.Cancelled),
        };
        foreach (var purchase in purchases)
        {
            var confirmed = purchase.Purchase == ClientPlanStatus.Confirmed;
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
                    StartDate = confirmed ? today : null,
                    EndDate = confirmed ? today.AddDays(13) : null,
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

        context.WorkoutLogs.Add(new WorkoutLog
        {
            User = client,
            Name = "Trening",
            Status = WorkoutLogStatus.Completed,
            StartedAt = now,
            CreatedAt = now,
        });
        context.HealthLogs.Add(new HealthLog { User = client, Date = today, WeightKg = 80m, CaloriesKcal = 2000 });

        await context.SaveChangesAsync();
        return trainer.Id;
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
