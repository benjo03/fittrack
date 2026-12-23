using System.Net;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Tests;

public sealed class ReportTests
{
    private const string AdminUsername = "boss";
    private const string Revenue = ApiRoutes.Reports + "/revenue";
    private const string Activity = ApiRoutes.Reports + "/user-activity";
    private const string March = "?from=2026-03-01&to=2026-03-31";

    private sealed record Session(TestApp App, string Admin) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private static DateTime Utc(int month, int day, int hour = 12, int minute = 0, int second = 0) =>
        new(2026, month, day, hour, minute, second, DateTimeKind.Utc);

    private static async Task<Session> StartAsync()
    {
        var app = await TestApp.StartAsync();
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));
        await app.RegisterAsync(AdminUsername);
        await app.WithDbAsync(async context =>
        {
            var adminRole = await context.Roles.SingleAsync(role => role.Name == AppRoles.Admin);
            (await context.Users.SingleAsync(user => user.Username == AdminUsername)).RoleId = adminRole.Id;
            await context.SaveChangesAsync();
        });
        using var login = await app.LoginAsync(AdminUsername, AuthTestHost.NewPassword);
        return new Session(app, (await login.ReadJsonAsync()).GetProperty("token").GetString()!);
    }

    private static async Task<int> AddUserAsync(
        Session session,
        string username,
        string firstName,
        string role = "client",
        bool isActive = true)
    {
        await session.App.RegisterAsync(username, role);
        var id = await session.App.UserIdAsync(username);
        await session.App.WithDbAsync(async context =>
        {
            var user = await context.Users.SingleAsync(item => item.Id == id);
            user.FirstName = firstName;
            user.LastName = "Test";
            user.IsActive = isActive;
            await context.SaveChangesAsync();
        });
        return id;
    }

    private static Plan NewPlan(int trainerId) => new()
    {
        TrainerId = trainerId,
        Name = "Plan",
        SplitType = new SplitType { Name = Guid.NewGuid().ToString("N") },
        DurationWeeks = 2,
        Price = 10m,
        IsTemplate = true,
        CreatedAt = Utc(1, 1),
    };

    private static Task AddPaymentAsync(
        Session session,
        int clientId,
        int trainerId,
        decimal amount,
        DateTime? paidAt,
        PaymentStatus status = PaymentStatus.Completed,
        decimal refunded = 0m) =>
        session.App.WithDbAsync(async context =>
        {
            context.Payments.Add(new Payment
            {
                ClientPlan = new ClientPlan
                {
                    ClientId = clientId,
                    Plan = NewPlan(trainerId),
                    Status = ClientPlanStatus.Cancelled,
                    CreatedAt = Utc(1, 1),
                },
                Amount = amount,
                RefundedAmount = refunded,
                Currency = "bam",
                Status = status,
                Provider = PaymentProvider.Stripe,
                ExternalPaymentId = $"pi_{Guid.NewGuid():N}",
                CreatedAt = Utc(1, 1),
                PaidAt = paidAt,
            });
            await context.SaveChangesAsync();
        });

    private static Task AddWorkoutAsync(
        Session session,
        int clientId,
        DateTime startedAt,
        WorkoutLogStatus status = WorkoutLogStatus.Completed) =>
        session.App.WithDbAsync(async context =>
        {
            context.WorkoutLogs.Add(new WorkoutLog
            {
                UserId = clientId,
                Name = "Trening",
                Status = status,
                StartedAt = startedAt,
                CreatedAt = startedAt,
            });
            await context.SaveChangesAsync();
        });

    private static Task AddHealthLogAsync(Session session, int clientId, DateOnly date) =>
        session.App.WithDbAsync(async context =>
        {
            context.HealthLogs.Add(new HealthLog { UserId = clientId, Date = date, WeightKg = 80m, CaloriesKcal = 2000 });
            await context.SaveChangesAsync();
        });

    private static Task AddClientPlanAsync(
        Session session,
        int clientId,
        int trainerId,
        ClientPlanStatus status,
        DateOnly? start,
        DateOnly? end) =>
        session.App.WithDbAsync(async context =>
        {
            context.ClientPlans.Add(new ClientPlan
            {
                ClientId = clientId,
                Plan = NewPlan(trainerId),
                Status = status,
                StartDate = start,
                EndDate = end,
                CreatedAt = Utc(1, 1),
            });
            await context.SaveChangesAsync();
        });

    private static async Task<JsonElement> ReadAsync(Session session, string route)
    {
        using var response = await session.App.SendAsync(HttpMethod.Get, route, session.Admin);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private static List<JsonElement> Items(JsonElement report) =>
        report.GetProperty("rows").GetProperty("items").EnumerateArray().ToList();

    private static List<(int Month, string Trainer, decimal Revenue, int Sold)> RevenueRows(JsonElement report) =>
        Items(report)
            .Select(row => (
                row.GetProperty("month").GetInt32(),
                row.GetProperty("trainerName").GetString()!,
                row.GetProperty("revenue").GetDecimal(),
                row.GetProperty("soldPlans").GetInt32()))
            .ToList();

    private static List<(string Name, int Workouts, int HealthLogs, int Plans)> ActivityRows(JsonElement report) =>
        Items(report)
            .Select(row => (
                row.GetProperty("clientName").GetString()!,
                row.GetProperty("completedWorkouts").GetInt32(),
                row.GetProperty("healthLogs").GetInt32(),
                row.GetProperty("plansInPeriod").GetInt32()))
            .ToList();

    [Theory]
    [InlineData(Revenue)]
    [InlineData(Activity)]
    public async Task Only_the_admin_reads_a_report(string report)
    {
        await using var session = await StartAsync();
        var client = await session.App.RegisterAsync("client1");
        var trainer = await session.App.RegisterAsync("trainer1", "trainer");

        using var anonymous = await session.App.SendAsync(HttpMethod.Get, report + March, null);
        using var asClient = await session.App.SendAsync(HttpMethod.Get, report + March, client);
        using var asTrainer = await session.App.SendAsync(HttpMethod.Get, report + March, trainer);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, asClient.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, asTrainer.StatusCode);
    }

    [Theory]
    [InlineData("?to=2026-03-31", "from", ReportMessages.FromRequired)]
    [InlineData("?from=2026-03-01", "to", ReportMessages.ToRequired)]
    [InlineData("?from=2026-03-02&to=2026-03-01", "to", ReportMessages.DateOrder)]
    [InlineData("?from=2024-03-01&to=2026-03-01", "to", ReportMessages.PeriodTooLong)]
    [InlineData("?from=2019-12-31&to=2020-03-01", "from", ReportMessages.DateOutOfRange)]
    [InlineData("?from=2100-01-01&to=9999-12-31", "to", ReportMessages.DateOutOfRange)]
    public async Task A_wrong_period_is_refused_by_both_reports(string query, string field, string message)
    {
        await using var session = await StartAsync();

        foreach (var report in new[] { Revenue, Activity })
        {
            using var response = await session.App.SendAsync(HttpMethod.Get, report + query, session.Admin);

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            var errors = (await response.ReadJsonAsync()).GetProperty("errors");
            Assert.Equal(message, errors.GetProperty(field)[0].GetString());
        }
    }

    [Fact]
    public async Task A_period_of_exactly_24_months_and_of_one_day_is_accepted()
    {
        await using var session = await StartAsync();

        await ReadAsync(session, Revenue + "?from=2024-03-01&to=2026-02-28");
        await ReadAsync(session, Activity + "?from=2026-03-01&to=2026-03-01");
    }

    [Fact]
    public async Task A_search_that_is_too_long_and_an_unknown_trainer_are_refused()
    {
        await using var session = await StartAsync();
        var client = await AddUserAsync(session, "client1", "Ana");

        using var search = await session.App.SendAsync(
            HttpMethod.Get, $"{Activity}{March}&search={new string('a', 101)}", session.Admin);
        Assert.Equal(HttpStatusCode.BadRequest, search.StatusCode);
        Assert.Equal(
            ValidationMessages.SearchLength,
            (await search.ReadJsonAsync()).GetProperty("errors").GetProperty("search")[0].GetString());

        foreach (var id in new[] { client, 999999 })
        {
            using var response = await session.App.SendAsync(
                HttpMethod.Get, $"{Revenue}{March}&trainerId={id}", session.Admin);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(
                ReportMessages.UnknownTrainer,
                (await response.ReadJsonAsync()).GetProperty("errors").GetProperty("trainerId")[0].GetString());
        }
    }

    [Fact]
    public async Task Revenue_is_grouped_by_month_and_trainer_and_counts_only_money_that_stayed()
    {
        await using var session = await StartAsync();
        var client = await AddUserAsync(session, "client1", "Ana");
        var amar = await AddUserAsync(session, "trainer1", "Amar", "trainer");
        var bakir = await AddUserAsync(session, "trainer2", "Bakir", "trainer", isActive: false);
        await AddPaymentAsync(session, client, bakir, 5m, Utc(3, 1, 0));
        await AddPaymentAsync(session, client, amar, 100m, Utc(3, 31, 23, 59, 59));
        await AddPaymentAsync(session, client, amar, 50m, Utc(3, 10), PaymentStatus.Refunded, refunded: 20m);
        await AddPaymentAsync(session, client, amar, 40m, Utc(3, 10), PaymentStatus.Refunded, refunded: 40m);
        await AddPaymentAsync(session, client, amar, 7m, null, PaymentStatus.Pending);
        await AddPaymentAsync(session, client, amar, 9m, Utc(3, 10), PaymentStatus.Failed);
        await AddPaymentAsync(session, client, amar, 1000m, Utc(2, 28, 23, 59, 59));
        await AddPaymentAsync(session, client, amar, 2000m, Utc(4, 1, 0));
        await AddPaymentAsync(session, client, amar, 3m, Utc(4, 2));

        var march = await ReadAsync(session, Revenue + March);

        Assert.Equal([(3, "Amar Test", 130m, 2), (3, "Bakir Test", 5m, 1)], RevenueRows(march));
        Assert.Equal(135m, march.GetProperty("totalRevenue").GetDecimal());
        Assert.Equal(3, march.GetProperty("totalSoldPlans").GetInt32());
        Assert.EndsWith("Z", march.GetProperty("generatedAt").GetString());

        var one = await ReadAsync(session, $"{Revenue}?from=2026-03-01&to=2026-04-30&trainerId={amar}");
        Assert.Equal([(3, "Amar Test", 130m, 2), (4, "Amar Test", 2003m, 2)], RevenueRows(one));
        Assert.Equal(2133m, one.GetProperty("totalRevenue").GetDecimal());
    }

    [Fact]
    public async Task An_empty_report_has_no_rows_and_zero_totals()
    {
        await using var session = await StartAsync();

        var revenue = await ReadAsync(session, Revenue + March);
        var activity = await ReadAsync(session, Activity + March);

        Assert.Empty(Items(revenue));
        Assert.Equal(0m, revenue.GetProperty("totalRevenue").GetDecimal());
        Assert.Empty(Items(activity));
        Assert.Equal(0, activity.GetProperty("totalCompletedWorkouts").GetInt32());
    }

    [Fact]
    public async Task Activity_counts_completed_workouts_and_health_entries_of_the_period()
    {
        await using var session = await StartAsync();
        var ana = await AddUserAsync(session, "client1", "Ana");
        await AddUserAsync(session, "client2", "Zlata", isActive: false);
        var emir = await AddUserAsync(session, "client3", "Emir");
        await AddWorkoutAsync(session, emir, Utc(3, 1, 0));
        await AddWorkoutAsync(session, emir, Utc(3, 31, 23, 59, 59));
        await AddWorkoutAsync(session, emir, Utc(2, 28, 23, 59, 59));
        await AddWorkoutAsync(session, emir, Utc(4, 1, 0));
        await AddWorkoutAsync(session, ana, Utc(3, 5), WorkoutLogStatus.Discarded);
        await AddWorkoutAsync(session, ana, Utc(3, 6), WorkoutLogStatus.InProgress);
        foreach (var day in new[] { new DateOnly(2026, 2, 28), new(2026, 3, 1), new(2026, 3, 31), new(2026, 4, 1) })
        {
            await AddHealthLogAsync(session, ana, day);
        }

        var report = await ReadAsync(session, Activity + March);

        // Most workouts first, then by name. The trainer and admin accounts are not listed.
        Assert.Equal(
            [("Emir Test", 2, 0, 0), ("Ana Test", 0, 2, 0), ("Zlata Test", 0, 0, 0)],
            ActivityRows(report));
        Assert.Equal([true, true, false], Items(report).Select(row => row.GetProperty("isActive").GetBoolean()));
        Assert.Equal(2, report.GetProperty("totalCompletedWorkouts").GetInt32());
        Assert.Equal(2, report.GetProperty("totalHealthLogs").GetInt32());
    }

    [Fact]
    public async Task A_plan_counts_when_it_was_confirmed_or_completed_and_ran_during_the_period()
    {
        await using var session = await StartAsync();
        var ana = await AddUserAsync(session, "client1", "Ana");
        var trainer = await AddUserAsync(session, "trainer1", "Amar", "trainer");
        var first = new DateOnly(2026, 3, 1);
        var last = new DateOnly(2026, 3, 31);
        // Counted: ends on the first day, starts on the last day, covers the whole period.
        await AddClientPlanAsync(session, ana, trainer, ClientPlanStatus.Completed, first.AddDays(-14), first);
        await AddClientPlanAsync(session, ana, trainer, ClientPlanStatus.Confirmed, last, last.AddDays(13));
        await AddClientPlanAsync(session, ana, trainer, ClientPlanStatus.Confirmed, first.AddDays(-5), last.AddDays(5));
        // Not counted: outside the period, or never ran.
        await AddClientPlanAsync(session, ana, trainer, ClientPlanStatus.Completed, first.AddDays(-14), first.AddDays(-1));
        await AddClientPlanAsync(session, ana, trainer, ClientPlanStatus.Confirmed, last.AddDays(1), last.AddDays(14));
        await AddClientPlanAsync(session, ana, trainer, ClientPlanStatus.Cancelled, first, last);
        await AddClientPlanAsync(session, ana, trainer, ClientPlanStatus.Pending, null, null);

        var report = await ReadAsync(session, Activity + March);

        Assert.Equal([("Ana Test", 0, 0, 3)], ActivityRows(report));
        Assert.Equal(3, report.GetProperty("totalPlansInPeriod").GetInt32());
    }

    [Fact]
    public async Task The_search_limits_the_rows_and_the_totals()
    {
        await using var session = await StartAsync();
        var ana = await AddUserAsync(session, "client1", "Ana");
        var emir = await AddUserAsync(session, "client2", "Emir");
        await AddWorkoutAsync(session, ana, Utc(3, 5));
        await AddWorkoutAsync(session, emir, Utc(3, 5));

        foreach (var term in new[] { "Emir", " client2 " })
        {
            var report = await ReadAsync(session, $"{Activity}{March}&search={Uri.EscapeDataString(term)}");

            Assert.Equal([("Emir Test", 1, 0, 0)], ActivityRows(report));
            Assert.Equal(1, report.GetProperty("totalCompletedWorkouts").GetInt32());
        }
    }

    [Fact]
    public async Task A_page_is_capped_and_the_totals_cover_all_pages()
    {
        await using var session = await StartAsync();
        var client = await AddUserAsync(session, "client1", "Ana");
        await AddUserAsync(session, "client2", "Emir");
        var trainer = await AddUserAsync(session, "trainer1", "Amar", "trainer");
        await AddPaymentAsync(session, client, trainer, 10m, Utc(3, 1));
        await AddPaymentAsync(session, client, trainer, 20m, Utc(4, 1));

        var revenue = await ReadAsync(session, Revenue + "?from=2026-03-01&to=2026-04-30&page=2&pageSize=1");
        var activity = await ReadAsync(session, Activity + March + "&pageSize=1000");

        Assert.Equal([(4, "Amar Test", 20m, 1)], RevenueRows(revenue));
        Assert.Equal(2, revenue.GetProperty("rows").GetProperty("totalCount").GetInt32());
        Assert.Equal(30m, revenue.GetProperty("totalRevenue").GetDecimal());
        Assert.Equal(PagingConstants.MaxPageSize, activity.GetProperty("rows").GetProperty("pageSize").GetInt32());
        Assert.Equal(2, activity.GetProperty("rows").GetProperty("totalCount").GetInt32());
    }
}
