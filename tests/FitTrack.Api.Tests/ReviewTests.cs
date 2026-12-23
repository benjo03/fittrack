using System.Net;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Auth;
using Microsoft.EntityFrameworkCore;

namespace FitTrack.Api.Tests;

public sealed class ReviewTests
{
    private const string AdminUsername = "boss";

    private sealed record Session(
        TestApp App,
        string Client,
        string Client2,
        string Trainer,
        string Admin,
        int ClientId,
        int TrainerId,
        int PlanId,
        int OtherPlanId) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private static async Task<Session> StartAsync()
    {
        var app = await TestApp.StartAsync();
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));
        var client = await app.RegisterAsync("client1");
        var client2 = await app.RegisterAsync("client2");
        var trainer = await app.RegisterAsync("trainer1", "trainer");
        await app.RegisterAsync(AdminUsername);
        await app.WithDbAsync(async context =>
        {
            var adminRole = await context.Roles.SingleAsync(role => role.Name == AppRoles.Admin);
            (await context.Users.SingleAsync(user => user.Username == AdminUsername)).RoleId = adminRole.Id;
            await context.SaveChangesAsync();
        });
        using var login = await app.LoginAsync(AdminUsername, AuthTestHost.NewPassword);
        var admin = (await login.ReadJsonAsync()).GetProperty("token").GetString()!;

        var trainerId = await app.UserIdAsync("trainer1");
        var planId = 0;
        var otherPlanId = 0;
        await app.WithDbAsync(async context =>
        {
            var split = new SplitType { Name = "Full body" };
            // The plan that gets rated is the older one, so only its rating can put it first in the catalog.
            var plan = NewPlan(trainerId, "Plan snage", split, DateTime.UtcNow.AddDays(-2));
            var other = NewPlan(trainerId, "Plan mase", split, DateTime.UtcNow.AddDays(-1));
            context.Plans.AddRange(plan, other);
            await context.SaveChangesAsync();
            planId = plan.Id;
            otherPlanId = other.Id;
        });
        return new Session(
            app, client, client2, trainer, admin, await app.UserIdAsync("client1"), trainerId, planId, otherPlanId);
    }

    private static Plan NewPlan(int trainerId, string name, SplitType split, DateTime createdAt) => new()
    {
        TrainerId = trainerId,
        Name = name,
        SplitType = split,
        DurationWeeks = 2,
        Price = 20m,
        IsTemplate = true,
        IsPublished = true,
        CreatedAt = createdAt,
    };

    private static async Task<int> AddPurchaseAsync(
        Session session,
        ClientPlanStatus status = ClientPlanStatus.Completed,
        int? clientId = null)
    {
        var id = 0;
        await session.App.WithDbAsync(async context =>
        {
            var clientPlan = new ClientPlan
            {
                ClientId = clientId ?? session.ClientId,
                PlanId = session.PlanId,
                Status = status,
                CreatedAt = DateTime.UtcNow,
            };
            context.Payments.Add(new Payment
            {
                ClientPlan = clientPlan,
                Amount = 20m,
                Currency = "bam",
                Status = PaymentStatus.Completed,
                Provider = PaymentProvider.Stripe,
                ExternalPaymentId = $"pi_{Guid.NewGuid():N}",
                CreatedAt = DateTime.UtcNow,
            });
            await context.SaveChangesAsync();
            id = clientPlan.Id;
        });
        return id;
    }

    private static Task<HttpResponseMessage> ReviewAsync(Session session, int id, object body, string? token = null) =>
        session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.ClientPlans}/{id}/review", token ?? session.Client, body);

    private static async Task<JsonElement> GetAsync(Session session, string route, string token)
    {
        using var response = await session.App.SendAsync(HttpMethod.Get, route, token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.ReadJsonAsync();
    }

    private static async Task<int> ReviewCountAsync(Session session)
    {
        var count = 0;
        await session.App.WithDbAsync(async context => count = await context.Reviews.CountAsync());
        return count;
    }

    [Fact]
    public async Task The_owner_rates_a_completed_plan_and_everyone_who_sees_the_purchase_sees_the_rating()
    {
        await using var session = await StartAsync();
        var id = await AddPurchaseAsync(session);
        var route = $"{ApiRoutes.ClientPlans}/{id}";
        Assert.Equal(JsonValueKind.Null, (await GetAsync(session, route, session.Client)).GetProperty("review").ValueKind);

        using var response = await ReviewAsync(session, id, new { rating = 4, comment = "  Dobar plan.  " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        foreach (var token in new[] { session.Client, session.Trainer, session.Admin })
        {
            var review = (await GetAsync(session, route, token)).GetProperty("review");
            Assert.Equal(4, review.GetProperty("rating").GetInt32());
            Assert.Equal("Dobar plan.", review.GetProperty("comment").GetString());
        }
    }

    [Fact]
    public async Task An_empty_comment_is_stored_as_no_comment()
    {
        await using var session = await StartAsync();
        var id = await AddPurchaseAsync(session);

        using var response = await ReviewAsync(session, id, new { rating = 5, comment = "   " });

        var review = (await response.ReadJsonAsync()).GetProperty("review");
        Assert.Equal(JsonValueKind.Null, review.GetProperty("comment").ValueKind);
    }

    [Theory]
    [InlineData(ClientPlanStatus.Pending)]
    [InlineData(ClientPlanStatus.Confirmed)]
    [InlineData(ClientPlanStatus.Cancelled)]
    public async Task A_plan_that_is_not_completed_cannot_be_rated(ClientPlanStatus status)
    {
        await using var session = await StartAsync();
        var id = await AddPurchaseAsync(session, status);

        using var response = await ReviewAsync(session, id, new { rating = 5 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(ClientPlanMessages.ReviewOnlyCompleted, await response.Content.ReadAsStringAsync());
        Assert.Equal(0, await ReviewCountAsync(session));
    }

    [Fact]
    public async Task A_second_rating_of_the_same_purchase_is_refused()
    {
        await using var session = await StartAsync();
        var id = await AddPurchaseAsync(session);
        using var first = await ReviewAsync(session, id, new { rating = 5 });

        using var second = await ReviewAsync(session, id, new { rating = 1 });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        Assert.Equal(1, await ReviewCountAsync(session));
    }

    [Fact]
    public async Task Only_the_client_who_bought_the_plan_can_rate_it()
    {
        await using var session = await StartAsync();
        var id = await AddPurchaseAsync(session);

        using var otherClient = await ReviewAsync(session, id, new { rating = 5 }, session.Client2);
        using var trainer = await ReviewAsync(session, id, new { rating = 5 }, session.Trainer);
        using var admin = await ReviewAsync(session, id, new { rating = 5 }, session.Admin);
        using var unknown = await ReviewAsync(session, id + 1000, new { rating = 5 });

        Assert.Equal(HttpStatusCode.NotFound, otherClient.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, trainer.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, admin.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
        Assert.Equal(0, await ReviewCountAsync(session));
    }

    [Theory]
    [InlineData(null, 0, "rating")]
    [InlineData(0, 0, "rating")]
    [InlineData(6, 0, "rating")]
    [InlineData(5, FieldLengths.Comment + 1, "comment")]
    public async Task Invalid_input_is_refused_with_the_field_named(int? rating, int commentLength, string field)
    {
        await using var session = await StartAsync();
        var id = await AddPurchaseAsync(session);

        using var response = await ReviewAsync(session, id, new { rating, comment = new string('a', commentLength) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        Assert.True(errors.TryGetProperty(field, out _), errors.ToString());
        Assert.Equal(0, await ReviewCountAsync(session));
    }

    [Fact]
    public async Task Ratings_change_the_averages_and_the_catalog_order()
    {
        await using var session = await StartAsync();
        var first = await AddPurchaseAsync(session);
        var second = await AddPurchaseAsync(session, clientId: await session.App.UserIdAsync("client2"));
        var sorted = $"{ApiRoutes.PlanCatalog}?sort=Rating";
        var before = (await GetAsync(session, sorted, session.Client)).GetProperty("items");
        Assert.Equal(session.OtherPlanId, before[0].GetProperty("id").GetInt32());

        using var fourStars = await ReviewAsync(session, first, new { rating = 4 });
        using var fiveStars = await ReviewAsync(session, second, new { rating = 5 }, session.Client2);

        var top = (await GetAsync(session, sorted, session.Client)).GetProperty("items")[0];
        Assert.Equal(session.PlanId, top.GetProperty("id").GetInt32());
        Assert.Equal(4.5, top.GetProperty("averageRating").GetDouble());
        Assert.Equal(2, top.GetProperty("reviewCount").GetInt32());
        var plans = (await GetAsync(session, ApiRoutes.Plans, session.Trainer)).GetProperty("items");
        var rated = plans.EnumerateArray().Single(plan => plan.GetProperty("id").GetInt32() == session.PlanId);
        Assert.Equal(4.5, rated.GetProperty("averageRating").GetDouble());
    }

    [Fact]
    public async Task The_seeded_completed_purchases_are_added_once_and_follow_the_real_path()
    {
        await using var app = await TestApp.StartAsync();
        await app.WithDbAsync(async context =>
        {
            await RoleSeeder.SeedAsync(context, CancellationToken.None);
            await CatalogSeeder.SeedAsync(context, CancellationToken.None);
            await UserSeeder.SeedAsync(context, new PasswordService(), CancellationToken.None);
            await PlanSeeder.SeedAsync(context, CancellationToken.None);
            await ClientPlanSeeder.SeedAsync(context, "bam", CancellationToken.None);
        });

        await app.WithDbAsync(async context =>
        {
            await ClientPlanSeeder.SeedAsync(context, "bam", CancellationToken.None);

            var purchases = await context.ClientPlans.AsNoTracking().Include(item => item.Plan).ToListAsync();
            var payments = await context.Payments.AsNoTracking().ToListAsync();
            var changes = await context.ClientPlanStatusChanges.AsNoTracking().ToListAsync();
            Assert.Equal(3, purchases.Count);
            Assert.Equal(3, payments.Count);
            Assert.All(payments, payment =>
            {
                Assert.Equal(PaymentStatus.Completed, payment.Status);
                Assert.StartsWith(PaymentConstants.SeedReferencePrefix, payment.ExternalPaymentId);
            });
            var clientOfTwo = purchases.GroupBy(item => item.ClientId).Single(group => group.Count() == 2);
            Assert.Equal(2, clientOfTwo.Select(item => item.PlanId).Distinct().Count());

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var completed = purchases.Where(item => item.Status == ClientPlanStatus.Completed).ToList();
            Assert.Equal(2, completed.Count);
            Assert.All(completed, item =>
            {
                Assert.True(item.EndDate < today);
                Assert.Equal(item.StartDate!.Value.AddDays((item.Plan.DurationWeeks!.Value * 7) - 1), item.EndDate);
                Assert.True(item.CompletedAt > item.ApprovedAt);
                Assert.True(item.CompletedAt < DateTime.UtcNow);
                Assert.NotNull(item.PersonalPlanId);
                var history = changes.Where(change => change.ClientPlanId == item.Id)
                    .OrderBy(change => change.ChangedAt)
                    .ToList();
                Assert.Equal(
                    [ClientPlanStatus.Confirmed, ClientPlanStatus.Completed],
                    history.Select(change => change.ToStatus));
                Assert.Equal(item.ApprovedAt, history[0].ChangedAt);
                Assert.Equal(item.CompletedAt, history[1].ChangedAt);
                Assert.Equal(item.ClientId, history[1].ChangedById);
            });
            Assert.Equal(1, await context.Reviews.CountAsync());
        });
    }
}
