using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Dtos.Notifications;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Messaging;
using FitTrack.Api.Services.Notifications;
using FitTrack.Api.Services.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace FitTrack.Api.Tests;

internal sealed class RecordingPusher : INotificationPusher
{
    private readonly ConcurrentQueue<(int UserId, NotificationResponse Notification)> _pushed = new();

    public bool Fails { get; set; }

    public IReadOnlyList<(int UserId, NotificationResponse Notification)> Pushed => _pushed.ToArray();

    public Task PushAsync(int userId, NotificationResponse notification, CancellationToken cancellationToken)
    {
        if (Fails)
        {
            throw new InvalidOperationException("The hub is not available.");
        }

        _pushed.Enqueue((userId, notification));
        return Task.CompletedTask;
    }
}

public sealed partial class NotificationTests
{
    private const string AdminUsername = "boss";

    private sealed record Session(
        TestApp App,
        FakePaymentService Payments,
        RecordingPusher Pusher,
        string Client,
        string Trainer,
        string Admin,
        int ClientId,
        int TrainerId,
        int PlanId) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();
    }

    private sealed class FixedUser(int userId) : ICurrentUserService
    {
        public bool IsAuthenticated => true;

        public int UserId => userId;

        public string? Role => AppRoles.Client;

        public bool IsInRole(string role) => role == AppRoles.Client;
    }

    private static async Task<Session> StartAsync()
    {
        var payments = new FakePaymentService();
        var pusher = new RecordingPusher();
        var app = await TestApp.StartAsync(configureServices: services =>
        {
            services.AddSingleton<IPaymentService>(payments);
            services.AddSingleton<IEmailPublisher>(new FakeEmailPublisher());
            services.AddSingleton<INotificationPusher>(pusher);
        });
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));

        var client = await app.RegisterAsync("client1");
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
        await app.WithDbAsync(async context =>
        {
            var plan = new Plan
            {
                TrainerId = trainerId,
                Name = "Snaga 12",
                Description = "Plan",
                SplitType = new SplitType { Name = "Full body" },
                DurationWeeks = 2,
                Price = 29.90m,
                IsTemplate = true,
                IsPublished = true,
                CreatedAt = DateTime.UtcNow,
            };
            context.Plans.Add(plan);
            await context.SaveChangesAsync();
            planId = plan.Id;
        });

        return new Session(app, payments, pusher, client, trainer, admin, await app.UserIdAsync("client1"), trainerId, planId);
    }

    private static async Task<int> BuyAsync(Session session, bool pay = true)
    {
        using var purchase = await session.App.SendAsync(
            HttpMethod.Post, ApiRoutes.ClientPlans, session.Client, new { planId = session.PlanId });
        Assert.Equal(HttpStatusCode.OK, purchase.StatusCode);
        var json = await purchase.ReadJsonAsync();
        var paymentId = json.GetProperty("paymentId").GetInt32();
        if (pay)
        {
            var externalId = "";
            await session.App.WithDbAsync(async context =>
                externalId = (await context.Payments.SingleAsync(payment => payment.Id == paymentId)).ExternalPaymentId!);
            session.Payments.Pay(externalId);
            using var verify = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Payments}/{paymentId}/verify", session.Client);
            Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        }

        return json.GetProperty("clientPlanId").GetInt32();
    }

    private static Task<HttpResponseMessage> ActAsync(Session session, int id, string action, string token, string? reason = null) =>
        session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.ClientPlans}/{id}/{action}", token, reason is null ? null : new { reason });

    private static async Task<List<Notification>> StoredAsync(Session session, int userId)
    {
        var result = new List<Notification>();
        await session.App.WithDbAsync(async context =>
            result = await context.Notifications.AsNoTracking().Where(item => item.UserId == userId).OrderBy(item => item.Id).ToListAsync());
        return result;
    }

    [Fact]
    public async Task A_paid_purchase_notifies_the_client_and_the_trainer_and_pushes_both()
    {
        await using var session = await StartAsync();

        await BuyAsync(session);

        var client = await StoredAsync(session, session.ClientId);
        var trainer = await StoredAsync(session, session.TrainerId);
        Assert.Equal(NotificationType.PaymentCompleted, Assert.Single(client).Type);
        Assert.Equal(NotificationType.PlanPurchased, Assert.Single(trainer).Type);
        Assert.False(client[0].IsRead);
        Assert.Equal(2, session.Pusher.Pushed.Count);
        Assert.Contains(session.Pusher.Pushed, item => item.UserId == session.ClientId && item.Notification.Type == NotificationType.PaymentCompleted);
        Assert.Contains(session.Pusher.Pushed, item => item.UserId == session.TrainerId && item.Notification.Type == NotificationType.PlanPurchased);
    }

    [Fact]
    public async Task An_unpaid_purchase_notifies_nobody()
    {
        await using var session = await StartAsync();

        await BuyAsync(session, pay: false);

        Assert.Empty(await StoredAsync(session, session.ClientId));
        Assert.Empty(await StoredAsync(session, session.TrainerId));
        Assert.Empty(session.Pusher.Pushed);
    }

    [Fact]
    public async Task Verifying_a_payment_twice_stores_and_pushes_each_notification_once()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);
        var paymentId = 0;
        await session.App.WithDbAsync(async context =>
            paymentId = (await context.Payments.SingleAsync(payment => payment.ClientPlanId == id)).Id);

        using var again = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Payments}/{paymentId}/verify", session.Client);

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Single(await StoredAsync(session, session.ClientId));
        Assert.Single(await StoredAsync(session, session.TrainerId));
        Assert.Equal(2, session.Pusher.Pushed.Count);
    }

    [Fact]
    public async Task Accepting_a_request_notifies_the_client()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);

        using var response = await ActAsync(session, id, "accept", session.Trainer);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var client = await StoredAsync(session, session.ClientId);
        Assert.Equal(NotificationType.PlanConfirmed, client.Last().Type);
        Assert.Contains(session.Pusher.Pushed, item => item.UserId == session.ClientId && item.Notification.Type == NotificationType.PlanConfirmed);
    }

    [Fact]
    public async Task Rejecting_a_request_notifies_the_client_with_a_refund_and_not_the_trainer()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);
        var trainerBefore = (await StoredAsync(session, session.TrainerId)).Count;

        using var response = await ActAsync(session, id, "reject", session.Trainer, "Nemam mjesta.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var client = await StoredAsync(session, session.ClientId);
        Assert.Contains(client, item => item.Type == NotificationType.PlanRejected && item.Body.Contains("Nemam mjesta."));
        Assert.Contains(client, item => item.Type == NotificationType.PaymentRefunded);
        Assert.Equal(trainerBefore, (await StoredAsync(session, session.TrainerId)).Count);
    }

    [Fact]
    public async Task A_client_cancelling_a_paid_plan_notifies_both_sides_and_the_refund()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);

        using var response = await ActAsync(session, id, "cancel", session.Client, "Predomislio sam se.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var client = await StoredAsync(session, session.ClientId);
        Assert.Contains(client, item => item.Type == NotificationType.PlanCancelled);
        Assert.Contains(client, item => item.Type == NotificationType.PaymentRefunded);
        var trainer = await StoredAsync(session, session.TrainerId);
        Assert.Contains(trainer, item => item.Type == NotificationType.PlanCancelled && item.Body.Contains("Predomislio sam se."));
    }

    [Fact]
    public async Task A_client_cancelling_an_unpaid_plan_notifies_only_the_client()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session, pay: false);

        using var response = await ActAsync(session, id, "cancel", session.Client, "Ne želim.");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var client = await StoredAsync(session, session.ClientId);
        Assert.Equal(NotificationType.PlanCancelled, Assert.Single(client).Type);
        Assert.Empty(await StoredAsync(session, session.TrainerId));
    }

    [Fact]
    public async Task A_failed_refund_stores_and_pushes_nothing_new()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);
        var storedBefore = (await StoredAsync(session, session.ClientId)).Count;
        var pushedBefore = session.Pusher.Pushed.Count;
        session.Payments.RefundFails = true;

        using var response = await ActAsync(session, id, "cancel", session.Client, "Predomislio sam se.");

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(storedBefore, (await StoredAsync(session, session.ClientId)).Count);
        Assert.Equal(pushedBefore, session.Pusher.Pushed.Count);
    }

    [Fact]
    public async Task A_verification_decision_notifies_the_trainer()
    {
        await using var session = await StartAsync();
        var verificationId = 0;
        await session.App.WithDbAsync(async context =>
            verificationId = (await context.TrainerVerifications.SingleAsync(item => item.TrainerId == session.TrainerId)).Id);

        using var verify = await session.App.SendAsync(
            HttpMethod.Post, $"{ApiRoutes.TrainerVerifications}/{verificationId}/verify", session.Admin);

        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        var trainer = await StoredAsync(session, session.TrainerId);
        Assert.Equal(NotificationType.TrainerVerificationResult, Assert.Single(trainer).Type);
        Assert.Contains(session.Pusher.Pushed, item => item.UserId == session.TrainerId);
    }

    [Fact]
    public async Task A_failing_push_does_not_fail_the_request_and_the_notification_stays()
    {
        await using var session = await StartAsync();
        session.Pusher.Fails = true;

        await BuyAsync(session);

        Assert.Single(await StoredAsync(session, session.ClientId));
        Assert.Contains(
            session.App.Logs.Entries,
            entry => entry.Level == Microsoft.Extensions.Logging.LogLevel.Error && entry.Message.Contains("could not be pushed"));
    }

    [Fact]
    public async Task The_list_shows_only_own_notifications_newest_first_and_counts_unread()
    {
        await using var session = await StartAsync();
        await BuyAsync(session);
        await ActAsync(session, 1, "accept", session.Trainer);

        using var list = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.Notifications, session.Client);
        using var count = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Notifications}/unread-count", session.Client);

        var json = await list.ReadJsonAsync();
        var items = json.GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(2, items.Count);
        Assert.Equal(nameof(NotificationType.PlanConfirmed), items[0].GetProperty("type").GetString());
        Assert.EndsWith("Z", items[0].GetProperty("createdAt").GetString());
        Assert.Equal(2, (await count.ReadJsonAsync()).GetProperty("count").GetInt32());
    }

    [Fact]
    public async Task The_page_size_is_capped()
    {
        await using var session = await StartAsync();
        await session.App.WithDbAsync(async context =>
        {
            for (var index = 0; index < PagingConstants.MaxPageSize + 5; index++)
            {
                context.Notifications.Add(new Notification
                {
                    UserId = session.ClientId,
                    Type = NotificationType.PlanConfirmed,
                    Title = "T",
                    Body = "B",
                    CreatedAt = DateTime.UtcNow,
                });
            }

            await context.SaveChangesAsync();
        });

        using var list = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Notifications}?pageSize=1000", session.Client);

        var json = await list.ReadJsonAsync();
        Assert.Equal(PagingConstants.MaxPageSize, json.GetProperty("items").GetArrayLength());
        Assert.Equal(PagingConstants.MaxPageSize + 5, json.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Marking_one_read_changes_the_count_and_a_foreign_notification_is_404()
    {
        await using var session = await StartAsync();
        await BuyAsync(session);
        var clientNotification = (await StoredAsync(session, session.ClientId)).Single();

        using var foreign = await session.App.SendAsync(
            HttpMethod.Post, $"{ApiRoutes.Notifications}/{clientNotification.Id}/read", session.Trainer);
        using var own = await session.App.SendAsync(
            HttpMethod.Post, $"{ApiRoutes.Notifications}/{clientNotification.Id}/read", session.Client);
        using var count = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Notifications}/unread-count", session.Client);

        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, own.StatusCode);
        Assert.Equal(0, (await count.ReadJsonAsync()).GetProperty("count").GetInt32());
        var stored = (await StoredAsync(session, session.ClientId)).Single();
        Assert.True(stored.IsRead);
        Assert.NotNull(stored.ReadAt);
    }

    [Fact]
    public async Task Mark_all_read_touches_only_the_callers_notifications()
    {
        await using var session = await StartAsync();
        await BuyAsync(session);

        using var response = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Notifications}/read-all", session.Client);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.All(await StoredAsync(session, session.ClientId), item => Assert.True(item.IsRead));
        Assert.All(await StoredAsync(session, session.TrainerId), item => Assert.False(item.IsRead));
    }

    [Fact]
    public async Task The_unread_filter_hides_read_notifications()
    {
        await using var session = await StartAsync();
        await BuyAsync(session);
        await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Notifications}/read-all", session.Client);

        using var list = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Notifications}?unreadOnly=true", session.Client);

        Assert.Equal(0, (await list.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
    }

    [Theory]
    [InlineData("GET", "/notifications")]
    [InlineData("GET", "/notifications/unread-count")]
    [InlineData("POST", "/notifications/1/read")]
    [InlineData("POST", "/notifications/read-all")]
    public async Task Notification_endpoints_need_a_token(string method, string path)
    {
        await using var session = await StartAsync();

        using var response = await session.App.SendAsync(new HttpMethod(method), path, token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task The_hub_rejects_a_connection_without_a_token()
    {
        await using var session = await StartAsync();

        using var response = await session.App.SendAsync(HttpMethod.Post, $"{NotificationConstants.HubPath}/negotiate?negotiateVersion=1", token: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task The_hub_accepts_a_valid_token_from_the_query_string()
    {
        await using var session = await StartAsync();

        using var response = await session.App.Client.PostAsync(
            $"{NotificationConstants.HubPath}/negotiate?negotiateVersion=1&{AuthConstants.HubAccessTokenParameter}={session.Client}",
            content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task The_hub_rejects_the_token_of_a_logged_out_user()
    {
        await using var session = await StartAsync();
        using var logout = await session.App.SendAsync(HttpMethod.Post, "/auth/logout", session.Client);

        using var response = await session.App.Client.PostAsync(
            $"{NotificationConstants.HubPath}/negotiate?negotiateVersion=1&{AuthConstants.HubAccessTokenParameter}={session.Client}",
            content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task The_request_log_never_contains_the_hub_token()
    {
        await using var session = await StartAsync();

        using var response = await session.App.Client.PostAsync(
            $"{NotificationConstants.HubPath}/negotiate?negotiateVersion=1&{AuthConstants.HubAccessTokenParameter}={session.Client}",
            content: null);

        Assert.DoesNotContain(session.App.Logs.Entries, entry => entry.Message.Contains(session.Client));
        Assert.DoesNotContain(session.App.Logs.Entries, entry => entry.Message.Contains(AuthConstants.HubAccessTokenParameter));
    }

    // The session has one active admin (boss). Adds one more active and one deactivated admin.
    private static async Task<(int Active, int Second, int Inactive)> AddAdminsAsync(Session session)
    {
        await session.App.RegisterAsync("boss2");
        await session.App.RegisterAsync("boss3");
        await session.App.WithDbAsync(async context =>
        {
            var adminRole = await context.Roles.SingleAsync(role => role.Name == AppRoles.Admin);
            foreach (var name in new[] { "boss2", "boss3" })
            {
                (await context.Users.SingleAsync(user => user.Username == name)).RoleId = adminRole.Id;
            }

            (await context.Users.SingleAsync(user => user.Username == "boss3")).IsActive = false;
            await context.SaveChangesAsync();
        });
        return (await session.App.UserIdAsync(AdminUsername), await session.App.UserIdAsync("boss2"), await session.App.UserIdAsync("boss3"));
    }

    [Fact]
    public async Task A_new_trainer_notifies_every_active_admin_and_nobody_else()
    {
        await using var session = await StartAsync();
        var (first, second, inactive) = await AddAdminsAsync(session);

        await session.App.RegisterAsync("newtrainer", "trainer");

        foreach (var adminId in new[] { first, second })
        {
            var stored = Assert.Single(await StoredAsync(session, adminId));
            Assert.Equal(NotificationType.TrainerAwaitsVerification, stored.Type);
            Assert.Equal(NotificationMessages.TrainerAwaitsVerificationTitle, stored.Title);
            Assert.Contains("Amar Test", stored.Body);
            Assert.Contains(session.Pusher.Pushed, item => item.UserId == adminId);
        }

        Assert.Empty(await StoredAsync(session, inactive));
        Assert.Empty(await StoredAsync(session, session.ClientId));
        Assert.Empty(await StoredAsync(session, session.TrainerId));
        Assert.Equal(2, session.Pusher.Pushed.Count);
    }

    [Fact]
    public async Task A_new_client_notifies_no_admin()
    {
        await using var session = await StartAsync();
        var (first, _, _) = await AddAdminsAsync(session);

        await session.App.RegisterAsync("newclient");

        Assert.Empty(await StoredAsync(session, first));
        Assert.Empty(session.Pusher.Pushed);
    }

    [Fact]
    public async Task A_refused_trainer_registration_notifies_no_admin()
    {
        await using var session = await StartAsync();
        var (first, _, _) = await AddAdminsAsync(session);

        using var response = await session.App.Client.PostAsJsonAsync("/auth/register/trainer", AuthTestHost.Registration("trainer1"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Empty(await StoredAsync(session, first));
        Assert.Empty(session.Pusher.Pushed);
    }

    [Fact]
    public async Task The_admin_reads_the_new_trainer_notification_in_the_list()
    {
        await using var session = await StartAsync();
        await AddAdminsAsync(session);
        await session.App.RegisterAsync("newtrainer", "trainer");

        using var list = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.Notifications, session.Admin);

        var items = (await list.ReadJsonAsync()).GetProperty("items").EnumerateArray().ToList();
        Assert.Equal(nameof(NotificationType.TrainerAwaitsVerification), Assert.Single(items).GetProperty("type").GetString());
    }

    private static (FitTrackDbContext Context, NotificationService Service, RecordingPusher Pusher) CreateService()
    {
        var context = new FitTrackDbContext(
            new DbContextOptionsBuilder<FitTrackDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var pusher = new RecordingPusher();
        var service = new NotificationService(context, new FixedUser(1), pusher, NullLogger<NotificationService>.Instance);
        return (context, service, pusher);
    }

    [Fact]
    public async Task Stage_alone_saves_and_pushes_nothing()
    {
        var (context, service, pusher) = CreateService();
        await using var _ = context;

        service.Stage(1, NotificationType.PlanConfirmed, "T", "B");
        await service.PushStagedAsync(CancellationToken.None);

        Assert.Equal(0, await context.Notifications.CountAsync());
        Assert.Empty(pusher.Pushed);
    }

    [Fact]
    public async Task Pushing_after_the_save_sends_the_stored_rows_once()
    {
        var (context, service, pusher) = CreateService();
        await using var _ = context;
        service.Stage(1, NotificationType.PlanConfirmed, "T", "B");
        await context.SaveChangesAsync();

        await service.PushStagedAsync(CancellationToken.None);
        await service.PushStagedAsync(CancellationToken.None);

        var pushed = Assert.Single(pusher.Pushed);
        Assert.NotEqual(0, pushed.Notification.Id);
    }

    [Fact]
    public async Task A_rolled_back_save_pushes_nothing()
    {
        var (context, service, pusher) = CreateService();
        await using var _ = context;
        service.Stage(1, NotificationType.PlanConfirmed, "T", "B");

        // What the cancel flow does when its transaction is rolled back.
        context.ChangeTracker.Clear();
        await service.PushStagedAsync(CancellationToken.None);

        Assert.Empty(pusher.Pushed);
        Assert.Equal(0, await context.Notifications.CountAsync());
    }

    [Fact]
    public async Task Discarded_rows_are_not_saved_by_a_later_save()
    {
        var (context, service, pusher) = CreateService();
        await using var _ = context;
        service.Stage(1, NotificationType.PlanConfirmed, "T", "B");

        service.DiscardStaged();
        await context.SaveChangesAsync();
        await service.PushStagedAsync(CancellationToken.None);

        Assert.Equal(0, await context.Notifications.CountAsync());
        Assert.Empty(pusher.Pushed);
    }
}
