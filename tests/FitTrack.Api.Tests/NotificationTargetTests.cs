using System.Net;
using System.Net.Http.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace FitTrack.Api.Tests;

public sealed partial class NotificationTests
{
    // Fails the save that writes notifications, which is the second save of a trainer registration.
    private sealed class FailOnNotificationsInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context!.ChangeTracker.Entries<Notification>().Any(entry => entry.State == EntityState.Added))
            {
                throw new DbUpdateException("The notification could not be saved.");
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }

    [Fact]
    public async Task A_paid_purchase_points_both_notifications_at_the_client_plan()
    {
        await using var session = await StartAsync();

        var id = await BuyAsync(session);

        Assert.All(await StoredAsync(session, session.ClientId), item => Assert.Equal(id, item.TargetId));
        Assert.All(await StoredAsync(session, session.TrainerId), item => Assert.Equal(id, item.TargetId));
        Assert.All(session.Pusher.Pushed, item => Assert.Equal(id, item.Notification.TargetId));
    }

    [Theory]
    [InlineData("accept", NotificationType.PlanConfirmed, null)]
    [InlineData("reject", NotificationType.PlanRejected, "Nemam mjesta.")]
    public async Task Trainer_decisions_point_the_clients_notifications_at_the_client_plan(string action, NotificationType type, string? reason)
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);

        await ActAsync(session, id, action, session.Trainer, reason);

        var client = await StoredAsync(session, session.ClientId);
        Assert.Equal(id, client.Single(item => item.Type == type).TargetId);
        Assert.All(client.Where(item => item.Type == NotificationType.PaymentRefunded), item => Assert.Equal(id, item.TargetId));
    }

    [Fact]
    public async Task A_client_cancelling_a_paid_plan_points_both_sides_and_the_refund_at_the_client_plan()
    {
        await using var session = await StartAsync();
        var id = await BuyAsync(session);

        await ActAsync(session, id, "cancel", session.Client, "Predomislio sam se.");

        var client = await StoredAsync(session, session.ClientId);
        Assert.Equal(id, client.Single(item => item.Type == NotificationType.PlanCancelled).TargetId);
        Assert.Equal(id, client.Single(item => item.Type == NotificationType.PaymentRefunded).TargetId);
        var trainer = await StoredAsync(session, session.TrainerId);
        Assert.Equal(id, trainer.Single(item => item.Type == NotificationType.PlanCancelled).TargetId);
    }

    [Fact]
    public async Task The_verification_result_has_no_target()
    {
        await using var session = await StartAsync();
        var verificationId = 0;
        await session.App.WithDbAsync(async context =>
            verificationId = (await context.TrainerVerifications.SingleAsync(item => item.TrainerId == session.TrainerId)).Id);

        using var verify = await session.App.SendAsync(
            HttpMethod.Post, $"{ApiRoutes.TrainerVerifications}/{verificationId}/verify", session.Admin);

        Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
        Assert.Null(Assert.Single(await StoredAsync(session, session.TrainerId)).TargetId);
    }

    [Fact]
    public async Task A_new_trainer_notifies_the_admin_with_the_verification_id_and_the_list_returns_it()
    {
        await using var session = await StartAsync();
        var adminId = await session.App.UserIdAsync(AdminUsername);

        await session.App.RegisterAsync("trainer9", "trainer");

        var verificationId = 0;
        await session.App.WithDbAsync(async context =>
            verificationId = (await context.TrainerVerifications.SingleAsync(item => item.Trainer.Username == "trainer9")).Id);
        var stored = Assert.Single(await StoredAsync(session, adminId));
        Assert.Equal(NotificationType.TrainerAwaitsVerification, stored.Type);
        Assert.Equal(verificationId, stored.TargetId);
        Assert.Contains(session.Pusher.Pushed, item => item.UserId == adminId && item.Notification.TargetId == verificationId);

        using var list = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.Notifications, session.Admin);
        var first = (await list.ReadJsonAsync()).GetProperty("items")[0];
        Assert.Equal(verificationId, first.GetProperty("targetId").GetInt32());
    }

    [Fact]
    public async Task A_failing_second_save_fails_the_registration_stores_no_notification_and_pushes_nothing()
    {
        var pusher = new RecordingPusher();
        await using var app = await TestApp.StartAsync(configureServices: services =>
        {
            services.AddSingleton<INotificationPusher>(pusher);
            services.ConfigureDbContext<FitTrackDbContext>(options => options.AddInterceptors(new FailOnNotificationsInterceptor()));
        });
        await app.WithDbAsync(async context =>
        {
            await RoleSeeder.SeedAsync(context, CancellationToken.None);
            var adminRole = await context.Roles.SingleAsync(role => role.Name == AppRoles.Admin);
            context.Users.Add(new User
            {
                Username = "boss",
                Email = "boss@example.com",
                PasswordHash = "hash",
                PasswordSalt = "salt",
                FirstName = "Boss",
                LastName = "Admin",
                RoleId = adminRole.Id,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            });
            await context.SaveChangesAsync();
        });

        using var response = await app.Client.PostAsJsonAsync("/auth/register/trainer", AuthTestHost.Registration("coach"));

        // The in-memory provider ignores transactions, so the rollback of the user itself is shown against SQL Server.
        Assert.False(response.IsSuccessStatusCode);
        Assert.Empty(pusher.Pushed);
        await app.WithDbAsync(async context =>
        {
            Assert.False(await context.Notifications.AnyAsync());
        });
    }

    [Fact]
    public async Task A_verification_can_be_read_by_id_by_an_admin_only()
    {
        await using var session = await StartAsync();
        var verificationId = 0;
        await session.App.WithDbAsync(async context =>
            verificationId = (await context.TrainerVerifications.SingleAsync(item => item.TrainerId == session.TrainerId)).Id);

        using var found = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.TrainerVerifications}/{verificationId}", session.Admin);
        using var missing = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.TrainerVerifications}/99999", session.Admin);
        using var forbidden = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.TrainerVerifications}/{verificationId}", session.Client);
        using var anonymous = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.TrainerVerifications}/{verificationId}", null);

        Assert.Equal(HttpStatusCode.OK, found.StatusCode);
        Assert.Equal("trainer1", (await found.ReadJsonAsync()).GetProperty("username").GetString());
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }
}
