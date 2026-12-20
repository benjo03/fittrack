using System.Net;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities.Enums;
using FitTrack.Api.Services.Messaging;
using FitTrack.Api.Services.Verification;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FitTrack.Api.Tests;

public class AdminManagementTests
{
    private const string AdminUsername = "boss";

    private sealed record Session(
        TestApp App,
        FakeEmailPublisher Publisher,
        string Admin,
        int AdminId,
        string Client,
        int ClientId,
        string Trainer,
        int TrainerId,
        int VerificationId) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => App.DisposeAsync();

        public Task<HttpResponseMessage> AsAdmin(HttpMethod method, string path, object? body = null) =>
            App.SendAsync(method, path, Admin, body);
    }

    private static async Task<Session> StartAsync()
    {
        var publisher = new FakeEmailPublisher();
        var app = await TestApp.StartAsync(configureServices: services => services.AddSingleton<IEmailPublisher>(publisher));
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));

        var client = await app.RegisterAsync("client1");
        var trainer = await app.RegisterAsync("trainer1", "trainer");
        await app.RegisterAsync(AdminUsername);
        await app.WithDbAsync(async context =>
        {
            var admin = await context.Roles.SingleAsync(role => role.Name == AppRoles.Admin);
            (await context.Users.SingleAsync(user => user.Username == AdminUsername)).RoleId = admin.Id;
            await context.SaveChangesAsync();
        });

        using var login = await app.LoginAsync(AdminUsername, AuthTestHost.NewPassword);
        var adminToken = (await login.ReadJsonAsync()).GetProperty("token").GetString()!;
        var trainerId = await app.UserIdAsync("trainer1");
        var verificationId = 0;
        await app.WithDbAsync(async context =>
            verificationId = await context.TrainerVerifications.Where(x => x.TrainerId == trainerId).Select(x => x.Id).SingleAsync());

        return new Session(
            app,
            publisher,
            adminToken,
            await app.UserIdAsync(AdminUsername),
            client,
            await app.UserIdAsync("client1"),
            trainer,
            trainerId,
            verificationId);
    }

    private static string Verify(int id) => $"{ApiRoutes.TrainerVerifications}/{id}/verify";

    private static string Reject(int id) => $"{ApiRoutes.TrainerVerifications}/{id}/reject";

    private static async Task<int> AddPendingTrainerAsync(Session session, string username)
    {
        await session.App.RegisterAsync(username, "trainer");
        var userId = await session.App.UserIdAsync(username);
        var id = 0;
        await session.App.WithDbAsync(async context =>
            id = await context.TrainerVerifications.Where(x => x.TrainerId == userId).Select(x => x.Id).SingleAsync());
        return id;
    }

    [Fact]
    public async Task Timestamps_are_serialized_as_utc_with_a_trailing_z_on_users_and_verifications()
    {
        await using var session = await StartAsync();
        await session.App.WithDbAsync(async context =>
        {
            var unspecified = new DateTime(2026, 12, 19, 20, 35, 28, DateTimeKind.Unspecified);
            (await context.Users.SingleAsync(user => user.Id == session.ClientId)).CreatedAt = unspecified;
            (await context.TrainerVerifications.SingleAsync(x => x.Id == session.VerificationId)).SubmittedAt = unspecified;
            await context.SaveChangesAsync();
        });

        using var users = await session.AsAdmin(HttpMethod.Get, $"{ApiRoutes.Users}?pageSize=100");
        using var verifications = await session.AsAdmin(HttpMethod.Get, ApiRoutes.TrainerVerifications);

        var createdAt = (await users.ReadJsonAsync()).GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("createdAt").GetString()!).ToList();
        var submittedAt = (await verifications.ReadJsonAsync()).GetProperty("items").EnumerateArray()
            .Select(item => item.GetProperty("submittedAt").GetString()!).ToList();
        Assert.All(createdAt, value => Assert.EndsWith("Z", value));
        Assert.All(submittedAt, value => Assert.EndsWith("Z", value));
        Assert.Contains("2026-12-19T20:35:28Z", createdAt);
    }

    [Theory]
    [InlineData(TrainerVerificationStatus.Pending, TrainerVerificationStatus.Verified, true)]
    [InlineData(TrainerVerificationStatus.Pending, TrainerVerificationStatus.Rejected, true)]
    [InlineData(TrainerVerificationStatus.Pending, TrainerVerificationStatus.Pending, false)]
    [InlineData(TrainerVerificationStatus.Verified, TrainerVerificationStatus.Pending, false)]
    [InlineData(TrainerVerificationStatus.Verified, TrainerVerificationStatus.Verified, false)]
    [InlineData(TrainerVerificationStatus.Verified, TrainerVerificationStatus.Rejected, false)]
    [InlineData(TrainerVerificationStatus.Rejected, TrainerVerificationStatus.Pending, false)]
    [InlineData(TrainerVerificationStatus.Rejected, TrainerVerificationStatus.Verified, false)]
    [InlineData(TrainerVerificationStatus.Rejected, TrainerVerificationStatus.Rejected, false)]
    public void Transition_table_allows_only_pending_to_a_decision(
        TrainerVerificationStatus from,
        TrainerVerificationStatus to,
        bool allowed) =>
        Assert.Equal(allowed, TrainerVerificationTransitions.IsAllowed(from, to));

    [Fact]
    public async Task Verification_endpoints_are_admin_only()
    {
        await using var session = await StartAsync();

        foreach (var token in new[] { session.Client, session.Trainer })
        {
            using var list = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.TrainerVerifications, token);
            using var verify = await session.App.SendAsync(HttpMethod.Post, Verify(session.VerificationId), token);
            using var users = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.Users, token);
            Assert.Equal(HttpStatusCode.Forbidden, list.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, verify.StatusCode);
            Assert.Equal(HttpStatusCode.Forbidden, users.StatusCode);
        }

        using var anonymous = await session.App.SendAsync(HttpMethod.Get, ApiRoutes.TrainerVerifications, null);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Rejecting_without_a_reason_is_refused_and_changes_nothing(string? reason)
    {
        await using var session = await StartAsync();

        using var response = await session.AsAdmin(HttpMethod.Post, Reject(session.VerificationId), new { reason });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        Assert.Equal(ValidationMessages.ReasonRequired, errors.GetProperty("reason")[0].GetString());
        Assert.Empty(session.Publisher.Messages);
        await session.App.WithDbAsync(async context =>
            Assert.Equal(TrainerVerificationStatus.Pending, (await context.TrainerVerifications.SingleAsync()).Status));
    }

    [Fact]
    public async Task Rejecting_with_a_too_long_reason_is_refused()
    {
        await using var session = await StartAsync();

        using var response = await session.AsAdmin(
            HttpMethod.Post,
            Reject(session.VerificationId),
            new { reason = new string('x', FieldLengths.Reason + 1) });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");
        Assert.Equal(ValidationMessages.ReasonLength, errors.GetProperty("reason")[0].GetString());
    }

    [Fact]
    public async Task Rejecting_stores_reviewer_time_and_reason_and_sends_the_reason_by_email()
    {
        await using var session = await StartAsync();
        var before = DateTime.UtcNow;

        using var response = await session.AsAdmin(
            HttpMethod.Post,
            Reject(session.VerificationId),
            new { reason = "  Nedostaju dokazi o iskustvu.  " });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("Rejected", body.GetProperty("status").GetString());
        Assert.Equal("Nedostaju dokazi o iskustvu.", body.GetProperty("rejectionReason").GetString());
        Assert.Equal("Amar Test", body.GetProperty("reviewedByName").GetString());

        await session.App.WithDbAsync(async context =>
        {
            var row = await context.TrainerVerifications.SingleAsync();
            Assert.Equal(session.AdminId, row.ReviewedById);
            Assert.True(row.ReviewedAt >= before);
            Assert.Equal("Nedostaju dokazi o iskustvu.", row.RejectionReason);
        });

        var email = Assert.Single(session.Publisher.Messages);
        Assert.Equal("trainer1@example.com", email.To);
        Assert.Equal(EmailTexts.TrainerRejectedSubject, email.Subject);
        Assert.DoesNotContain("Nedostaju", email.Subject);
        Assert.Contains("Nedostaju dokazi o iskustvu.", email.Body);
        Assert.Matches(@"\d{2}\.\d{2}\.\d{4}\. \d{2}:\d{2} UTC", email.Body);
    }

    [Fact]
    public async Task Verifying_sets_the_status_the_trainer_sees_and_sends_an_email()
    {
        await using var session = await StartAsync();

        using var response = await session.AsAdmin(HttpMethod.Post, Verify(session.VerificationId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Verified", (await response.ReadJsonAsync()).GetProperty("status").GetString());
        using var me = await session.App.SendAsync(HttpMethod.Get, "/users/me", session.Trainer);
        Assert.Equal("Verified", (await me.ReadJsonAsync()).GetProperty("trainerVerificationStatus").GetString());

        var email = Assert.Single(session.Publisher.Messages);
        Assert.Equal(EmailTexts.TrainerVerifiedSubject, email.Subject);
        await session.App.WithDbAsync(async context =>
        {
            var row = await context.TrainerVerifications.SingleAsync();
            Assert.Equal(session.AdminId, row.ReviewedById);
            Assert.Null(row.RejectionReason);
        });
    }

    [Fact]
    public async Task A_decided_request_cannot_be_decided_again()
    {
        await using var session = await StartAsync();
        (await session.AsAdmin(HttpMethod.Post, Verify(session.VerificationId))).Dispose();

        using var verifyAgain = await session.AsAdmin(HttpMethod.Post, Verify(session.VerificationId));
        using var rejectAfter = await session.AsAdmin(HttpMethod.Post, Reject(session.VerificationId), new { reason = "Ipak ne." });

        Assert.Equal(HttpStatusCode.BadRequest, verifyAgain.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, rejectAfter.StatusCode);
        Assert.Equal(
            AdminMessages.VerificationNotPending(TrainerVerificationStatus.Verified),
            (await rejectAfter.ReadJsonAsync()).GetProperty("detail").GetString());
        Assert.Single(session.Publisher.Messages);
    }

    [Fact]
    public async Task A_rejected_request_stays_rejected()
    {
        await using var session = await StartAsync();
        (await session.AsAdmin(HttpMethod.Post, Reject(session.VerificationId), new { reason = "Ne." })).Dispose();

        using var response = await session.AsAdmin(HttpMethod.Post, Verify(session.VerificationId));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await session.App.WithDbAsync(async context =>
            Assert.Equal(TrainerVerificationStatus.Rejected, (await context.TrainerVerifications.SingleAsync()).Status));
    }

    [Fact]
    public async Task A_missing_email_does_not_undo_the_decision()
    {
        await using var session = await StartAsync();
        session.Publisher.Fails = true;

        using var response = await session.AsAdmin(HttpMethod.Post, Verify(session.VerificationId));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await session.App.WithDbAsync(async context =>
            Assert.Equal(TrainerVerificationStatus.Verified, (await context.TrainerVerifications.SingleAsync()).Status));
        Assert.Contains(session.App.Logs.Entries, entry => entry.Level == Microsoft.Extensions.Logging.LogLevel.Error);
    }

    [Fact]
    public async Task Unknown_verification_returns_404()
    {
        await using var session = await StartAsync();

        using var response = await session.AsAdmin(HttpMethod.Post, Verify(9999));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Status_is_a_concurrency_token_so_a_second_decision_cannot_overwrite_the_first()
    {
        await using var session = await StartAsync();
        await using var first = session.App.Services.CreateAsyncScope();
        await using var second = session.App.Services.CreateAsyncScope();
        var firstContext = first.ServiceProvider.GetRequiredService<FitTrackDbContext>();
        var secondContext = second.ServiceProvider.GetRequiredService<FitTrackDbContext>();

        var staleRow = await firstContext.TrainerVerifications.SingleAsync();
        (await secondContext.TrainerVerifications.SingleAsync()).Status = TrainerVerificationStatus.Rejected;
        await secondContext.SaveChangesAsync();

        staleRow.Status = TrainerVerificationStatus.Verified;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => firstContext.SaveChangesAsync());
    }

    [Fact]
    public async Task Verification_list_filters_by_status_and_search_and_puts_the_newest_decision_first()
    {
        await using var session = await StartAsync();
        var otherId = await AddPendingTrainerAsync(session, "trainer2");
        (await session.AsAdmin(HttpMethod.Post, Verify(session.VerificationId))).Dispose();
        (await session.AsAdmin(HttpMethod.Post, Reject(otherId), new { reason = "Ne." })).Dispose();

        using var pending = await session.AsAdmin(HttpMethod.Get, $"{ApiRoutes.TrainerVerifications}?status=Pending");
        using var decided = await session.AsAdmin(HttpMethod.Get, ApiRoutes.TrainerVerifications);
        using var search = await session.AsAdmin(HttpMethod.Get, $"{ApiRoutes.TrainerVerifications}?search=trainer2");

        Assert.Equal(0, (await pending.ReadJsonAsync()).GetProperty("totalCount").GetInt32());
        var all = (await decided.ReadJsonAsync()).GetProperty("items");
        Assert.Equal("trainer2", all[0].GetProperty("username").GetString());
        Assert.Equal("trainer1", all[1].GetProperty("username").GetString());
        var found = (await search.ReadJsonAsync()).GetProperty("items");
        Assert.Equal(1, found.GetArrayLength());
        Assert.Equal("Rejected", found[0].GetProperty("status").GetString());
    }

    [Fact]
    public async Task Verification_list_caps_the_page_size()
    {
        await using var session = await StartAsync();

        using var response = await session.AsAdmin(HttpMethod.Get, $"{ApiRoutes.TrainerVerifications}?pageSize=1000");

        Assert.Equal(PagingConstants.MaxPageSize, (await response.ReadJsonAsync()).GetProperty("pageSize").GetInt32());
    }

    [Fact]
    public async Task Users_list_searches_filters_by_role_and_hides_secrets()
    {
        await using var session = await StartAsync();

        using var all = await session.AsAdmin(HttpMethod.Get, ApiRoutes.Users);
        using var trainers = await session.AsAdmin(HttpMethod.Get, $"{ApiRoutes.Users}?role={AppRoles.Trainer}");
        using var search = await session.AsAdmin(HttpMethod.Get, $"{ApiRoutes.Users}?search=client1");
        using var invalid = await session.AsAdmin(HttpMethod.Get, $"{ApiRoutes.Users}?role=Owner");

        var allBody = await all.ReadJsonAsync();
        Assert.Equal(3, allBody.GetProperty("totalCount").GetInt32());
        Assert.False(allBody.GetProperty("items")[0].TryGetProperty("passwordHash", out _));
        Assert.False(allBody.GetProperty("items")[0].TryGetProperty("tokenVersion", out _));
        var trainerItems = (await trainers.ReadJsonAsync()).GetProperty("items");
        Assert.Equal(1, trainerItems.GetArrayLength());
        Assert.Equal("Pending", trainerItems[0].GetProperty("trainerVerificationStatus").GetString());
        Assert.Equal("client1", (await search.ReadJsonAsync()).GetProperty("items")[0].GetProperty("username").GetString());
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task Admin_edit_changes_contact_data_only_and_keeps_the_health_data()
    {
        await using var session = await StartAsync();
        await session.App.WithDbAsync(async context =>
        {
            var user = await context.Users.SingleAsync(x => x.Id == session.ClientId);
            user.HeightCm = 180;
            user.DateOfBirth = new DateOnly(1995, 5, 5);
            await context.SaveChangesAsync();
        });

        using var response = await session.AsAdmin(
            HttpMethod.Put,
            $"{ApiRoutes.Users}/{session.ClientId}",
            new { firstName = "  Kemal ", lastName = "Novi", email = "novi@example.com", phoneNumber = "+38761123456", bio = (string?)null });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.ReadJsonAsync();
        Assert.Equal("Kemal", body.GetProperty("firstName").GetString());
        Assert.Equal("client1", body.GetProperty("username").GetString());
        Assert.Equal(AppRoles.Client, body.GetProperty("role").GetString());
        await session.App.WithDbAsync(async context =>
        {
            var user = await context.Users.SingleAsync(x => x.Id == session.ClientId);
            Assert.Equal(180, user.HeightCm);
            Assert.Equal(new DateOnly(1995, 5, 5), user.DateOfBirth);
        });
    }

    [Fact]
    public async Task Admin_edit_validates_email_format_duplicates_and_the_trainer_bio()
    {
        await using var session = await StartAsync();
        var path = $"{ApiRoutes.Users}/{session.ClientId}";

        using var badFormat = await session.AsAdmin(HttpMethod.Put, path, new { firstName = "A", lastName = "B", email = "nije-email" });
        using var taken = await session.AsAdmin(HttpMethod.Put, path, new { firstName = "A", lastName = "B", email = "trainer1@example.com" });
        using var noBio = await session.AsAdmin(
            HttpMethod.Put,
            $"{ApiRoutes.Users}/{session.TrainerId}",
            new { firstName = "A", lastName = "B", email = "trainer1@example.com", bio = " " });

        Assert.Equal(HttpStatusCode.BadRequest, badFormat.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, taken.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noBio.StatusCode);
        Assert.Equal(ValidationMessages.Required, (await noBio.ReadJsonAsync()).GetProperty("errors").GetProperty("bio")[0].GetString());
    }

    [Fact]
    public async Task Unknown_user_returns_404()
    {
        await using var session = await StartAsync();

        using var get = await session.AsAdmin(HttpMethod.Get, $"{ApiRoutes.Users}/9999");
        using var deactivate = await session.AsAdmin(HttpMethod.Post, $"{ApiRoutes.Users}/9999/deactivate");

        Assert.Equal(HttpStatusCode.NotFound, get.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deactivate.StatusCode);
    }

    [Fact]
    public async Task Admin_password_change_needs_no_old_password_and_ends_the_users_session()
    {
        await using var session = await StartAsync();
        using var before = await session.App.SendAsync(HttpMethod.Get, "/users/me", session.Client);
        Assert.Equal(HttpStatusCode.OK, before.StatusCode);

        using var response = await session.AsAdmin(
            HttpMethod.Put,
            $"{ApiRoutes.Users}/{session.ClientId}/password",
            new { newPassword = "NovaLozinka9", confirmPassword = "NovaLozinka9" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        using var after = await session.App.SendAsync(HttpMethod.Get, "/users/me", session.Client);
        using var oldLogin = await session.App.LoginAsync("client1", AuthTestHost.NewPassword);
        using var newLogin = await session.App.LoginAsync("client1", "NovaLozinka9");
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, oldLogin.StatusCode);
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
    }

    [Fact]
    public async Task Admin_password_change_applies_the_password_rules()
    {
        await using var session = await StartAsync();
        var path = $"{ApiRoutes.Users}/{session.ClientId}/password";

        using var weak = await session.AsAdmin(HttpMethod.Put, path, new { newPassword = "kratka", confirmPassword = "kratka" });
        using var mismatch = await session.AsAdmin(HttpMethod.Put, path, new { newPassword = "NovaLozinka9", confirmPassword = "Druga1234" });

        Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);
        Assert.Equal(ValidationMessages.Password, (await weak.ReadJsonAsync()).GetProperty("errors").GetProperty("newPassword")[0].GetString());
        Assert.Equal(HttpStatusCode.BadRequest, mismatch.StatusCode);
        using var login = await session.App.LoginAsync("client1", AuthTestHost.NewPassword);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Deactivating_stops_an_existing_token_at_once_and_activating_does_not_revive_it()
    {
        await using var session = await StartAsync();
        // The call fills the token-state cache, which is what a deactivation has to overwrite.
        using var warm = await session.App.SendAsync(HttpMethod.Get, "/users/me", session.Client);
        Assert.Equal(HttpStatusCode.OK, warm.StatusCode);

        using var deactivate = await session.AsAdmin(HttpMethod.Post, $"{ApiRoutes.Users}/{session.ClientId}/deactivate");

        Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
        Assert.False((await deactivate.ReadJsonAsync()).GetProperty("isActive").GetBoolean());
        using var blocked = await session.App.SendAsync(HttpMethod.Get, "/users/me", session.Client);
        using var login = await session.App.LoginAsync("client1", AuthTestHost.NewPassword);
        Assert.Equal(HttpStatusCode.Unauthorized, blocked.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, login.StatusCode);
        Assert.Equal(ValidationMessages.AccountDeactivated, (await login.ReadJsonAsync()).GetProperty("detail").GetString());

        using var activate = await session.AsAdmin(HttpMethod.Post, $"{ApiRoutes.Users}/{session.ClientId}/activate");

        Assert.True((await activate.ReadJsonAsync()).GetProperty("isActive").GetBoolean());
        using var oldToken = await session.App.SendAsync(HttpMethod.Get, "/users/me", session.Client);
        using var newLogin = await session.App.LoginAsync("client1", AuthTestHost.NewPassword);
        Assert.Equal(HttpStatusCode.Unauthorized, oldToken.StatusCode);
        Assert.Equal(HttpStatusCode.OK, newLogin.StatusCode);
    }

    [Fact]
    public async Task An_admin_cannot_deactivate_their_own_account()
    {
        await using var session = await StartAsync();

        using var response = await session.AsAdmin(HttpMethod.Post, $"{ApiRoutes.Users}/{session.AdminId}/deactivate");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(AdminMessages.CannotDeactivateSelf, (await response.ReadJsonAsync()).GetProperty("detail").GetString());
        using var me = await session.App.SendAsync(HttpMethod.Get, "/users/me", session.Admin);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task Repeating_activation_or_deactivation_is_refused_with_a_message()
    {
        await using var session = await StartAsync();

        using var already = await session.AsAdmin(HttpMethod.Post, $"{ApiRoutes.Users}/{session.ClientId}/activate");
        (await session.AsAdmin(HttpMethod.Post, $"{ApiRoutes.Users}/{session.ClientId}/deactivate")).Dispose();
        using var twice = await session.AsAdmin(HttpMethod.Post, $"{ApiRoutes.Users}/{session.ClientId}/deactivate");

        Assert.Equal(AdminMessages.AlreadyActive, (await already.ReadJsonAsync()).GetProperty("detail").GetString());
        Assert.Equal(AdminMessages.AlreadyInactive, (await twice.ReadJsonAsync()).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Me_route_still_belongs_to_the_current_user_controller()
    {
        await using var session = await StartAsync();

        using var response = await session.App.SendAsync(HttpMethod.Get, "/users/me", session.Client);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("client1", (await response.ReadJsonAsync()).GetProperty("username").GetString());
    }
}
