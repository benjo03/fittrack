using System.Collections.Concurrent;
using System.Net;
using FitTrack.Api.Constants;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Dtos.Chat;
using FitTrack.Api.Entities;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Hubs;
using FitTrack.Api.Services.Chat;
using FitTrack.Api.Services.CurrentUser;
using FitTrack.Api.Services.Notifications;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FitTrack.Api.Tests;

internal sealed class RecordingChatPusher : IChatPusher
{
    private readonly ConcurrentQueue<(int ClientPlanId, MessageResponse Message)> _pushed = new();

    private readonly ConcurrentQueue<(int ClientPlanId, MessagesReadResponse Read, bool SavedAtPush)> _reads = new();

    public IReadOnlyList<(int ClientPlanId, MessageResponse Message)> Pushed => _pushed.ToArray();

    public IReadOnlyList<(int ClientPlanId, MessagesReadResponse Read, bool SavedAtPush)> Reads => _reads.ToArray();

    // Looks at the database at the moment of the push, to show that the push comes after the save.
    public Func<Task<bool>>? IsReadSaved { get; set; }

    public async Task PushReadAsync(int clientPlanId, MessagesReadResponse read, CancellationToken cancellationToken)
    {
        var saved = IsReadSaved is not null && await IsReadSaved();
        _reads.Enqueue((clientPlanId, read, saved));
    }

    public Task PushAsync(int clientPlanId, MessageResponse message, CancellationToken cancellationToken)
    {
        _pushed.Enqueue((clientPlanId, message));
        return Task.CompletedTask;
    }
}

public sealed class ChatTests
{
    private sealed record Session(
        TestApp App,
        RecordingChatPusher Chat,
        string Client,
        string Trainer,
        string Stranger,
        int ClientId,
        int TrainerId,
        int StrangerId,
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

    private sealed class FakeCallerContext(int userId) : HubCallerContext
    {
        public override string ConnectionId => "connection-" + userId;

        public override string? UserIdentifier => userId.ToString();

        public override System.Security.Claims.ClaimsPrincipal? User => null;

        public override IDictionary<object, object?> Items { get; } = new Dictionary<object, object?>();

        public override Microsoft.AspNetCore.Http.Features.IFeatureCollection Features =>
            new Microsoft.AspNetCore.Http.Features.FeatureCollection();

        public override CancellationToken ConnectionAborted => CancellationToken.None;

        public override void Abort()
        {
        }
    }

    private sealed class FakeGroups : IGroupManager
    {
        public List<(string ConnectionId, string Group)> Added { get; } = [];

        public Task AddToGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default)
        {
            Added.Add((connectionId, groupName));
            return Task.CompletedTask;
        }

        public Task RemoveFromGroupAsync(string connectionId, string groupName, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;
    }

    private static async Task<Session> StartAsync(ClientPlanStatus status = ClientPlanStatus.Confirmed)
    {
        var chat = new RecordingChatPusher();
        var app = await TestApp.StartAsync(configureServices: services =>
        {
            services.AddSingleton<IChatPusher>(chat);
            services.AddSingleton<INotificationPusher>(new RecordingPusher());
        });
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));

        var client = await app.RegisterAsync("client1");
        var trainer = await app.RegisterAsync("trainer1", "trainer");
        var stranger = await app.RegisterAsync("client2");
        var trainerId = await app.UserIdAsync("trainer1");
        var clientId = await app.UserIdAsync("client1");

        var planId = await AddClientPlanAsync(app, clientId, trainerId, status);
        return new Session(app, chat, client, trainer, stranger, clientId, trainerId, await app.UserIdAsync("client2"), planId);
    }

    private static async Task<int> AddClientPlanAsync(TestApp app, int clientId, int trainerId, ClientPlanStatus status)
    {
        var id = 0;
        await app.WithDbAsync(async context =>
        {
            var plan = new Plan
            {
                TrainerId = trainerId,
                Name = "Snaga " + Guid.NewGuid().ToString("N")[..6],
                Description = "Plan",
                SplitType = new SplitType { Name = "Full body " + Guid.NewGuid().ToString("N")[..6] },
                DurationWeeks = 2,
                Price = 29.90m,
                IsTemplate = true,
                IsPublished = true,
                CreatedAt = DateTime.UtcNow,
            };
            var clientPlan = new ClientPlan { ClientId = clientId, Plan = plan, Status = status, CreatedAt = DateTime.UtcNow };
            context.ClientPlans.Add(clientPlan);
            await context.SaveChangesAsync();
            id = clientPlan.Id;
        });
        return id;
    }

    private static string MessagesPath(int planId) => $"{ApiRoutes.Chat}/conversations/{planId}/messages";

    private static Task<HttpResponseMessage> SendTextAsync(Session session, string token, string content, int? planId = null) =>
        session.App.SendAsync(HttpMethod.Post, MessagesPath(planId ?? session.PlanId), token, new { content });

    private static async Task<List<Notification>> NotificationsOfAsync(Session session, int userId)
    {
        var result = new List<Notification>();
        await session.App.WithDbAsync(async context =>
            result = await context.Notifications.AsNoTracking().Where(item => item.UserId == userId).OrderBy(item => item.Id).ToListAsync());
        return result;
    }

    [Fact]
    public async Task Sending_stores_the_message_pushes_it_to_the_conversation_and_notifies_the_other_party()
    {
        await using var session = await StartAsync();

        using var response = await SendTextAsync(session, session.Client, "  Zdravo treneru  ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.ReadJsonAsync();
        Assert.Equal("Zdravo treneru", json.GetProperty("content").GetString());
        var pushed = Assert.Single(session.Chat.Pushed);
        Assert.Equal(session.PlanId, pushed.ClientPlanId);
        Assert.Equal(AppRoles.Client, pushed.Message.SenderRole);

        var notification = Assert.Single(await NotificationsOfAsync(session, session.TrainerId));
        Assert.Equal(NotificationType.NewMessage, notification.Type);
        Assert.Equal(session.PlanId, notification.TargetId);
        Assert.DoesNotContain("Zdravo", notification.Body);
        Assert.Empty(await NotificationsOfAsync(session, session.ClientId));
    }

    [Fact]
    public async Task A_second_message_does_not_add_a_notification_while_one_is_unread_and_reading_clears_it()
    {
        await using var session = await StartAsync();
        (await SendTextAsync(session, session.Client, "Prva")).Dispose();
        (await SendTextAsync(session, session.Client, "Druga")).Dispose();
        Assert.Single(await NotificationsOfAsync(session, session.TrainerId));

        using var read = await session.App.SendAsync(
            HttpMethod.Post, $"{ApiRoutes.Chat}/conversations/{session.PlanId}/read", session.Trainer);
        Assert.Equal(HttpStatusCode.NoContent, read.StatusCode);
        var afterRead = await NotificationsOfAsync(session, session.TrainerId);
        Assert.True(Assert.Single(afterRead).IsRead);

        (await SendTextAsync(session, session.Client, "Treća")).Dispose();
        var all = await NotificationsOfAsync(session, session.TrainerId);
        Assert.Equal(2, all.Count);
        Assert.False(all[1].IsRead);
    }

    [Fact]
    public async Task Reading_marks_only_the_other_partys_messages()
    {
        await using var session = await StartAsync();
        (await SendTextAsync(session, session.Client, "Od klijenta")).Dispose();
        (await SendTextAsync(session, session.Trainer, "Od trenera")).Dispose();

        (await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Chat}/conversations/{session.PlanId}/read", session.Trainer)).Dispose();

        var messages = new List<Message>();
        await session.App.WithDbAsync(async context => messages = await context.Messages.AsNoTracking().ToListAsync());
        Assert.NotNull(messages.Single(message => message.SenderId == session.ClientId).ReadAt);
        Assert.Null(messages.Single(message => message.SenderId == session.TrainerId).ReadAt);
    }

    [Fact]
    public async Task A_third_user_cannot_read_send_mark_read_or_open_the_conversation()
    {
        await using var session = await StartAsync();
        (await SendTextAsync(session, session.Client, "Privatno")).Dispose();

        using var history = await session.App.SendAsync(HttpMethod.Get, MessagesPath(session.PlanId), session.Stranger);
        using var send = await SendTextAsync(session, session.Stranger, "Upad");
        using var read = await session.App.SendAsync(
            HttpMethod.Post, $"{ApiRoutes.Chat}/conversations/{session.PlanId}/read", session.Stranger);
        using var one = await session.App.SendAsync(
            HttpMethod.Get, $"{ApiRoutes.Chat}/conversations/{session.PlanId}", session.Stranger);

        Assert.Equal(HttpStatusCode.Forbidden, history.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, send.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, read.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, one.StatusCode);
        Assert.Single(session.Chat.Pushed);
    }

    private static (ChatHub Hub, FakeGroups Groups) HubFor(Session session, int userId, IServiceScope scope)
    {
        var groups = new FakeGroups();
        var service = new ChatService(
            scope.ServiceProvider.GetRequiredService<FitTrack.Api.Data.FitTrackDbContext>(),
            new FixedUser(userId),
            scope.ServiceProvider.GetRequiredService<INotificationService>(),
            session.Chat,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<ChatService>.Instance);
        return (new ChatHub(service) { Context = new FakeCallerContext(userId), Groups = groups }, groups);
    }

    [Fact]
    public async Task The_hub_lets_the_client_and_the_trainer_join_and_rejects_a_third_user()
    {
        await using var session = await StartAsync();

        foreach (var userId in new[] { session.ClientId, session.TrainerId })
        {
            using var scope = session.App.Services.CreateScope();
            var (hub, groups) = HubFor(session, userId, scope);
            await hub.JoinConversation(session.PlanId);
            Assert.Equal(ChatConstants.GroupFor(session.PlanId), Assert.Single(groups.Added).Group);
        }

        using var strangerScope = session.App.Services.CreateScope();
        var (strangerHub, strangerGroups) = HubFor(session, session.StrangerId, strangerScope);
        await Assert.ThrowsAsync<HubException>(() => strangerHub.JoinConversation(session.PlanId));
        Assert.Empty(strangerGroups.Added);

        using var missingScope = session.App.Services.CreateScope();
        var (missingHub, _) = HubFor(session, session.ClientId, missingScope);
        await Assert.ThrowsAsync<HubException>(() => missingHub.JoinConversation(session.PlanId + 100));
    }

    [Fact]
    public async Task Sending_needs_a_confirmed_plan_but_history_stays_readable_when_it_has_messages()
    {
        await using var session = await StartAsync();
        (await SendTextAsync(session, session.Client, "Dok je potvrđen")).Dispose();
        foreach (var status in new[] { ClientPlanStatus.Completed, ClientPlanStatus.Cancelled })
        {
            await session.App.WithDbAsync(async context =>
            {
                (await context.ClientPlans.SingleAsync(item => item.Id == session.PlanId)).Status = status;
                await context.SaveChangesAsync();
            });

            using var send = await SendTextAsync(session, session.Client, "Kasno");
            using var history = await session.App.SendAsync(HttpMethod.Get, MessagesPath(session.PlanId), session.Client);

            Assert.Equal(HttpStatusCode.BadRequest, send.StatusCode);
            Assert.Equal(HttpStatusCode.OK, history.StatusCode);
            Assert.Equal(1, (await history.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
        }
    }

    [Theory]
    [InlineData(ClientPlanStatus.Pending)]
    [InlineData(ClientPlanStatus.Cancelled)]
    public async Task A_plan_without_chat_has_no_conversation(ClientPlanStatus status)
    {
        await using var session = await StartAsync(status);

        using var history = await session.App.SendAsync(HttpMethod.Get, MessagesPath(session.PlanId), session.Client);
        using var send = await SendTextAsync(session, session.Client, "Zdravo");
        using var list = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Chat}/conversations", session.Client);

        Assert.Equal(HttpStatusCode.NotFound, history.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, send.StatusCode);
        Assert.Equal(0, (await list.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task Empty_and_too_long_messages_are_rejected_with_the_limit_in_the_text()
    {
        await using var session = await StartAsync();

        using var empty = await SendTextAsync(session, session.Client, "   ");
        using var tooLong = await SendTextAsync(session, session.Client, new string('a', FieldLengths.MessageContent + 1));
        using var maximum = await SendTextAsync(session, session.Client, new string('a', FieldLengths.MessageContent));

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Contains(ChatMessages.ContentLength, await tooLong.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, maximum.StatusCode);
    }

    [Fact]
    public async Task An_inactive_sender_cannot_send()
    {
        await using var session = await StartAsync();
        await session.App.WithDbAsync(async context =>
        {
            (await context.Users.SingleAsync(user => user.Id == session.ClientId)).IsActive = false;
            await context.SaveChangesAsync();
        });
        var service = session.App.Services.CreateScope();
        var chat = new ChatService(
            service.ServiceProvider.GetRequiredService<FitTrack.Api.Data.FitTrackDbContext>(),
            new FixedUser(session.ClientId),
            service.ServiceProvider.GetRequiredService<INotificationService>(),
            session.Chat,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<ChatService>.Instance);

        var exception = await Assert.ThrowsAsync<FitTrack.Api.Exceptions.ForbiddenException>(() =>
            chat.SendAsync(session.PlanId, new SendMessageRequest { Content = "Zdravo" }, CancellationToken.None));

        Assert.Equal(ChatMessages.SenderInactive, exception.Message);
        Assert.Empty(session.Chat.Pushed);
        service.Dispose();
    }

    [Fact]
    public async Task History_is_newest_first_paged_and_capped()
    {
        await using var session = await StartAsync();
        await session.App.WithDbAsync(async context =>
        {
            var start = DateTime.UtcNow.AddHours(-3);
            for (var i = 1; i <= 5; i++)
            {
                context.Messages.Add(new Message
                {
                    ClientPlanId = session.PlanId,
                    SenderId = session.ClientId,
                    Content = "Poruka " + i,
                    SentAt = start.AddMinutes(i),
                });
            }

            await context.SaveChangesAsync();
        });

        using var first = await session.App.SendAsync(HttpMethod.Get, MessagesPath(session.PlanId) + "?page=1&pageSize=2", session.Trainer);
        using var second = await session.App.SendAsync(HttpMethod.Get, MessagesPath(session.PlanId) + "?page=2&pageSize=2", session.Trainer);
        using var huge = await session.App.SendAsync(HttpMethod.Get, MessagesPath(session.PlanId) + "?pageSize=1000", session.Trainer);

        var firstItems = (await first.ReadJsonAsync()).GetProperty("items");
        var secondItems = (await second.ReadJsonAsync()).GetProperty("items");
        Assert.Equal("Poruka 5", firstItems[0].GetProperty("content").GetString());
        Assert.Equal("Poruka 4", firstItems[1].GetProperty("content").GetString());
        Assert.Equal("Poruka 3", secondItems[0].GetProperty("content").GetString());
        Assert.Equal(PagingConstants.MaxPageSize, (await huge.ReadJsonAsync()).GetProperty("pageSize").GetInt32());
    }

    [Fact]
    public async Task The_conversation_list_shows_unread_counts_and_the_last_message()
    {
        await using var session = await StartAsync();
        (await SendTextAsync(session, session.Client, new string('x', 200))).Dispose();
        (await SendTextAsync(session, session.Client, "Druga")).Dispose();

        using var trainerList = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Chat}/conversations", session.Trainer);
        using var clientList = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Chat}/conversations", session.Client);
        using var count = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Chat}/unread-count", session.Trainer);

        var forTrainer = (await trainerList.ReadJsonAsync()).GetProperty("items")[0];
        Assert.Equal(2, forTrainer.GetProperty("unreadCount").GetInt32());
        Assert.Equal("Druga", forTrainer.GetProperty("lastMessage").GetString());
        Assert.Equal(0, (await clientList.ReadJsonAsync()).GetProperty("items")[0].GetProperty("unreadCount").GetInt32());
        Assert.Equal(1, (await count.ReadJsonAsync()).GetProperty("count").GetInt32());
        Assert.True(forTrainer.GetProperty("canSend").GetBoolean());
    }

    [Fact]
    public async Task A_long_last_message_is_cut_in_the_list()
    {
        await using var session = await StartAsync();
        (await SendTextAsync(session, session.Client, new string('x', 200))).Dispose();

        using var list = await session.App.SendAsync(HttpMethod.Get, $"{ApiRoutes.Chat}/conversations", session.Trainer);

        var preview = (await list.ReadJsonAsync()).GetProperty("items")[0].GetProperty("lastMessage").GetString()!;
        Assert.Equal(ChatConstants.PreviewLength, preview.Length);
    }


    [Fact]
    public async Task Reading_pushes_MessagesRead_after_the_save_with_no_message_text()
    {
        await using var session = await StartAsync();
        (await SendTextAsync(session, session.Client, "tajna-poruka-456")).Dispose();
        session.Chat.IsReadSaved = async () =>
        {
            var saved = false;
            await session.App.WithDbAsync(async context =>
                saved = await context.Messages.AnyAsync(message => message.ReadAt != null));
            return saved;
        };

        (await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Chat}/conversations/{session.PlanId}/read", session.Trainer)).Dispose();

        var (planId, read, savedAtPush) = Assert.Single(session.Chat.Reads);
        Assert.Equal(session.PlanId, planId);
        Assert.Equal(AppRoles.Trainer, read.ReaderRole);
        Assert.True(savedAtPush);
        var sentAt = DateTime.MinValue;
        await session.App.WithDbAsync(async context => sentAt = (await context.Messages.SingleAsync()).SentAt);
        Assert.Equal(sentAt, read.UpTo);
        Assert.True(read.ReadAt >= read.UpTo);
        Assert.DoesNotContain("tajna-poruka-456", System.Text.Json.JsonSerializer.Serialize(read));
    }

    [Fact]
    public async Task Reading_pushes_nothing_when_nothing_was_unread_or_the_caller_is_not_a_member()
    {
        await using var session = await StartAsync();
        (await SendTextAsync(session, session.Client, "Zdravo")).Dispose();

        using var own = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Chat}/conversations/{session.PlanId}/read", session.Client);
        using var stranger = await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Chat}/conversations/{session.PlanId}/read", session.Stranger);
        (await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Chat}/conversations/{session.PlanId}/read", session.Trainer)).Dispose();
        (await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Chat}/conversations/{session.PlanId}/read", session.Trainer)).Dispose();

        Assert.Equal(HttpStatusCode.NoContent, own.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, stranger.StatusCode);
        var read = Assert.Single(session.Chat.Reads);
        Assert.Equal(AppRoles.Trainer, read.Read.ReaderRole);
    }

    [Fact]
    public async Task The_client_reading_pushes_the_client_role()
    {
        await using var session = await StartAsync();
        (await SendTextAsync(session, session.Trainer, "Odgovor")).Dispose();

        (await session.App.SendAsync(HttpMethod.Post, $"{ApiRoutes.Chat}/conversations/{session.PlanId}/read", session.Client)).Dispose();

        Assert.Equal(AppRoles.Client, Assert.Single(session.Chat.Reads).Read.ReaderRole);
    }
    [Fact]
    public async Task Sending_logs_no_message_text()
    {
        await using var session = await StartAsync();

        (await SendTextAsync(session, session.Client, "tajna-poruka-123")).Dispose();

        Assert.DoesNotContain(session.App.Logs.Entries, entry => entry.Message.Contains("tajna-poruka-123"));
    }
}
