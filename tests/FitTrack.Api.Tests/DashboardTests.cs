using System.Net;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Tests;

public sealed class DashboardTests
{
    private const string AdminUsername = "boss";

    private sealed record Session(TestApp App, string Admin, int ClientId) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private static DateTime ThisMonth
    {
        get
        {
            var now = DateTime.UtcNow;
            return new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        }
    }

    private static async Task<Session> StartAsync()
    {
        var app = await TestApp.StartAsync();
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));
        await app.RegisterAsync("client1");
        await app.RegisterAsync(AdminUsername);
        await app.WithDbAsync(async context =>
        {
            var adminRole = await context.Roles.SingleAsync(role => role.Name == AppRoles.Admin);
            (await context.Users.SingleAsync(user => user.Username == AdminUsername)).RoleId = adminRole.Id;
            await context.SaveChangesAsync();
        });
        using var login = await app.LoginAsync(AdminUsername, AuthTestHost.NewPassword);
        var admin = (await login.ReadJsonAsync()).GetProperty("token").GetString()!;
        return new Session(app, admin, await app.UserIdAsync("client1"));
    }

    private static async Task<int> AddTrainerAsync(
        Session session,
        string firstName,
        TrainerVerificationStatus verification = TrainerVerificationStatus.Verified,
        bool isActive = true)
    {
        var username = $"trainer_{Guid.NewGuid():N}"[..20];
        await session.App.RegisterAsync(username, "trainer");
        var id = await session.App.UserIdAsync(username);
        await session.App.WithDbAsync(async context =>
        {
            var user = await context.Users.SingleAsync(item => item.Id == id);
            user.FirstName = firstName;
            user.LastName = "Trener";
            user.IsActive = isActive;
            (await context.TrainerVerifications.SingleAsync(item => item.TrainerId == id)).Status = verification;
            await context.SaveChangesAsync();
        });
        return id;
    }

    // One purchase of a new plan of the trainer with its payment row.
    private static Task AddPaymentAsync(
        Session session,
        int trainerId,
        decimal amount,
        DateTime? paidAt,
        PaymentStatus status = PaymentStatus.Completed,
        decimal refunded = 0m,
        ClientPlanStatus clientPlanStatus = ClientPlanStatus.Completed) =>
        session.App.WithDbAsync(async context =>
        {
            var plan = new Plan
            {
                TrainerId = trainerId,
                Name = "Plan",
                SplitType = new SplitType { Name = Guid.NewGuid().ToString("N") },
                DurationWeeks = 2,
                Price = amount,
                IsTemplate = true,
                CreatedAt = DateTime.UtcNow,
            };
            context.Payments.Add(new Payment
            {
                ClientPlan = new ClientPlan
                {
                    ClientId = session.ClientId,
                    Plan = plan,
                    Status = clientPlanStatus,
                    CreatedAt = DateTime.UtcNow,
                },
                Amount = amount,
                RefundedAmount = refunded,
                Currency = "bam",
                Status = status,
                Provider = PaymentProvider.Stripe,
                ExternalPaymentId = $"pi_{Guid.NewGuid():N}",
                CreatedAt = DateTime.UtcNow,
                PaidAt = paidAt,
            });
            await context.SaveChangesAsync();
        });

    private static async Task<JsonElement> DashboardAsync(Session session, string query = "")
    {
        using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Dashboard}{query}", session.Admin);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private static decimal Total(JsonElement dashboard) => dashboard.GetProperty("totalRevenue").GetDecimal();

    private static int Number(JsonElement dashboard, string name) => dashboard.GetProperty(name).GetInt32();

    private static List<(int Year, int Month, decimal Revenue)> Months(JsonElement dashboard) =>
        dashboard.GetProperty("monthlyRevenue").EnumerateArray()
            .Select(row => (
                row.GetProperty("year").GetInt32(),
                row.GetProperty("month").GetInt32(),
                row.GetProperty("revenue").GetDecimal()))
            .ToList();

    private static List<(string Name, decimal Revenue, int Sold)> Top(JsonElement dashboard) =>
        dashboard.GetProperty("topTrainers").EnumerateArray()
            .Select(row => (
                row.GetProperty("trainerName").GetString()!,
                row.GetProperty("revenue").GetDecimal(),
                row.GetProperty("soldPlans").GetInt32()))
            .ToList();

    [Fact]
    public async Task An_empty_database_gives_zeros_and_a_row_for_every_month()
    {
        await using var session = await StartAsync();

        var dashboard = await DashboardAsync(session);

        Assert.Equal(0m, Total(dashboard));
        Assert.Equal(0, Number(dashboard, "activePlans"));
        Assert.Equal(0, Number(dashboard, "trainers"));
        Assert.Equal(1, Number(dashboard, "clients"));
        var months = Months(dashboard);
        Assert.Equal(12, months.Count);
        Assert.Equal((ThisMonth.Year, ThisMonth.Month, 0m), months[^1]);
        Assert.All(months, row => Assert.Equal(0m, row.Revenue));
        Assert.Empty(Top(dashboard));
        Assert.EndsWith("Z", dashboard.GetProperty("generatedAt").GetString());
    }

    [Fact]
    public async Task Only_paid_money_that_was_not_refunded_is_revenue()
    {
        await using var session = await StartAsync();
        var trainer = await AddTrainerAsync(session, "Amar");
        var now = DateTime.UtcNow;
        await AddPaymentAsync(session, trainer, 100m, now);
        await AddPaymentAsync(session, trainer, 50m, now, PaymentStatus.Refunded, refunded: 20m);
        await AddPaymentAsync(session, trainer, 40m, now, PaymentStatus.Refunded, refunded: 40m);
        await AddPaymentAsync(session, trainer, 7m, null, PaymentStatus.Pending);
        await AddPaymentAsync(session, trainer, 9m, now, PaymentStatus.Failed);

        var dashboard = await DashboardAsync(session);

        Assert.Equal(130m, Total(dashboard));
        Assert.Equal(130m, Months(dashboard)[^1].Revenue);
        // The partly refunded sale counts, the fully refunded one does not.
        Assert.Equal(("Amar Trener", 130m, 2), Assert.Single(Top(dashboard)));
    }

    [Fact]
    public async Task A_payment_belongs_to_the_utc_month_it_was_made_in()
    {
        await using var session = await StartAsync();
        var trainer = await AddTrainerAsync(session, "Amar");
        await AddPaymentAsync(session, trainer, 10m, ThisMonth);
        await AddPaymentAsync(session, trainer, 20m, ThisMonth.AddSeconds(-1));

        var months = Months(await DashboardAsync(session));

        var previous = ThisMonth.AddMonths(-1);
        Assert.Equal((previous.Year, previous.Month, 20m), months[^2]);
        Assert.Equal((ThisMonth.Year, ThisMonth.Month, 10m), months[^1]);
    }

    [Fact]
    public async Task The_period_limits_the_chart_and_the_top_trainers_but_not_the_cards()
    {
        await using var session = await StartAsync();
        var recent = await AddTrainerAsync(session, "Amar");
        var older = await AddTrainerAsync(session, "Bakir");
        await AddPaymentAsync(session, recent, 10m, ThisMonth.AddMonths(-5), clientPlanStatus: ClientPlanStatus.Confirmed);
        await AddPaymentAsync(session, older, 30m, ThisMonth.AddMonths(-6).AddDays(1));
        await AddPaymentAsync(session, older, 100m, ThisMonth.AddMonths(-23));
        await AddPaymentAsync(session, older, 1000m, ThisMonth.AddMonths(-24));

        var six = await DashboardAsync(session, "?months=6");
        var twelve = await DashboardAsync(session, "?months=12");
        var all = await DashboardAsync(session, "?months=24");

        Assert.Equal(6, Months(six).Count);
        Assert.Equal(10m, Months(six).Sum(row => row.Revenue));
        Assert.Equal([("Amar Trener", 10m, 1)], Top(six));
        Assert.Equal(40m, Months(twelve).Sum(row => row.Revenue));
        Assert.Equal([("Bakir Trener", 30m, 1), ("Amar Trener", 10m, 1)], Top(twelve));
        Assert.Equal(24, Months(all).Count);
        Assert.Equal([("Bakir Trener", 130m, 2), ("Amar Trener", 10m, 1)], Top(all));
        foreach (var dashboard in new[] { six, twelve, all })
        {
            Assert.Equal(1140m, Total(dashboard));
            Assert.Equal(1, Number(dashboard, "activePlans"));
            Assert.Equal(2, Number(dashboard, "trainers"));
            Assert.Equal(1, Number(dashboard, "clients"));
        }
    }

    [Theory]
    [InlineData("?months=0")]
    [InlineData("?months=13")]
    [InlineData("?months=-6")]
    public async Task Another_period_is_refused(string query)
    {
        await using var session = await StartAsync();

        using var response = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Dashboard}{query}", session.Admin);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        Assert.Equal(DashboardMessages.Period, errors.GetProperty("months")[0].GetString());
    }

    [Fact]
    public async Task The_top_list_holds_five_trainers_by_revenue_then_name()
    {
        await using var session = await StartAsync();
        var now = DateTime.UtcNow;
        foreach (var (name, amount) in new[]
        {
            ("Faruk", 10m), ("Edin", 20m), ("Dino", 30m), ("Ciril", 50m), ("Bakir", 50m), ("Amar", 60m),
        })
        {
            await AddPaymentAsync(session, await AddTrainerAsync(session, name), amount, now);
        }

        var gone = await AddTrainerAsync(session, "Goran", isActive: false);
        await AddPaymentAsync(session, gone, 70m, now);
        var refunded = await AddTrainerAsync(session, "Hamo");
        await AddPaymentAsync(session, refunded, 500m, now, PaymentStatus.Refunded, refunded: 500m);

        var top = Top(await DashboardAsync(session));

        // A deactivated trainer keeps the place its history earned.
        Assert.Equal(
            ["Goran Trener", "Amar Trener", "Bakir Trener", "Ciril Trener", "Dino Trener"],
            top.Select(row => row.Name));
    }

    [Fact]
    public async Task The_counts_skip_inactive_accounts_and_unverified_trainers()
    {
        await using var session = await StartAsync();
        var trainer = await AddTrainerAsync(session, "Amar");
        await AddTrainerAsync(session, "Bakir", TrainerVerificationStatus.Pending);
        await AddTrainerAsync(session, "Ciril", TrainerVerificationStatus.Rejected);
        await AddTrainerAsync(session, "Dino", isActive: false);
        await session.App.RegisterAsync("client2");
        await session.App.WithDbAsync(async context =>
        {
            (await context.Users.SingleAsync(user => user.Username == "client2")).IsActive = false;
            await context.SaveChangesAsync();
        });
        foreach (var status in Enum.GetValues<ClientPlanStatus>())
        {
            await AddPaymentAsync(session, trainer, 1m, DateTime.UtcNow, clientPlanStatus: status);
        }

        var dashboard = await DashboardAsync(session);

        Assert.Equal(1, Number(dashboard, "trainers"));
        Assert.Equal(1, Number(dashboard, "clients"));
        Assert.Equal(1, Number(dashboard, "activePlans"));
    }

    [Fact]
    public async Task A_read_is_cached_until_a_refresh_reads_the_changed_data()
    {
        await using var session = await StartAsync();
        var trainer = await AddTrainerAsync(session, "Amar");
        await AddPaymentAsync(session, trainer, 10m, DateTime.UtcNow);
        var first = await DashboardAsync(session);
        await DashboardAsync(session, "?months=6");

        await AddPaymentAsync(session, trainer, 5m, DateTime.UtcNow);
        var cached = await DashboardAsync(session);

        Assert.Equal(10m, Total(cached));
        Assert.Equal(first.GetProperty("generatedAt").GetString(), cached.GetProperty("generatedAt").GetString());

        var refreshed = await DashboardAsync(session, "?refresh=true");

        Assert.Equal(15m, Total(refreshed));
        // The fresh result is what normal reads get now, and no other period keeps the old totals.
        var after = await DashboardAsync(session);
        Assert.Equal(refreshed.GetProperty("generatedAt").GetString(), after.GetProperty("generatedAt").GetString());
        Assert.Equal(15m, Total(await DashboardAsync(session, "?months=6")));
    }

    [Theory]
    [InlineData("")]
    [InlineData("?refresh=true")]
    public async Task Only_the_admin_reads_the_dashboard(string query)
    {
        await using var session = await StartAsync();
        var client = await session.App.RegisterAsync("client3");
        var trainer = await session.App.RegisterAsync("trainer9", "trainer");
        var route = $"{ApiRoutes.Dashboard}{query}";

        using var anonymous = await session.App.SendAsync(HttpMethod.Get, route, null);
        using var asClient = await session.App.SendAsync(HttpMethod.Get, route, client);
        using var asTrainer = await session.App.SendAsync(HttpMethod.Get, route, trainer);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, asClient.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, asTrainer.StatusCode);
    }
}
