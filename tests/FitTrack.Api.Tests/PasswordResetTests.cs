using System.Net;
using System.Text.RegularExpressions;
using FitTrack.Api.Constants;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Services.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

namespace FitTrack.Api.Tests;

public class PasswordResetTests
{
    private const string Username = "resetuser";
    private const string Email = "resetuser@example.com";
    private const string ChangedPassword = "Changed456";

    private static async Task<(TestApp App, FakeEmailPublisher Publisher, string Token)> StartAsync()
    {
        var publisher = new FakeEmailPublisher();
        var app = await TestApp.StartAsync(
            configureServices: services => services.AddSingleton<IEmailPublisher>(publisher));
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));
        var token = await app.RegisterAsync(Username);
        return (app, publisher, token);
    }

    private static Task<HttpResponseMessage> ForgotAsync(TestApp app, string email) =>
        app.SendAsync(HttpMethod.Post, "/auth/forgot-password", token: null, new { email });

    private static Task<HttpResponseMessage> ResetAsync(
        TestApp app,
        string code,
        string email = Email,
        string newPassword = ChangedPassword,
        string? confirmPassword = null) =>
        app.SendAsync(
            HttpMethod.Post,
            "/auth/reset-password",
            token: null,
            new { email, code, newPassword, confirmPassword = confirmPassword ?? newPassword });

    // The test host has no broker, so the code is read from the message the Worker would send.
    private static string CodeFrom(FakeEmailPublisher publisher) =>
        Regex.Match(publisher.Messages[^1].Body, "[0-9]{6}").Value;

    private static string WrongCode(string code) => code == "000000" ? "000001" : "000000";

    // Drops the one-per-minute limit and the attempt counters.
    private static void ClearLimits(TestApp app) =>
        ((MemoryCache)app.Services.GetRequiredService<IMemoryCache>()).Clear();

    private static async Task<string> MessageOfAsync(HttpResponseMessage response) =>
        (await response.ReadJsonAsync()).GetProperty("message").GetString()!;

    private static async Task<string> DetailOfAsync(HttpResponseMessage response) =>
        (await response.ReadJsonAsync()).GetProperty("detail").GetString()!;

    [Fact]
    public async Task Forgot_password_answers_the_same_for_known_unknown_and_limited_requests()
    {
        var (app, publisher, _) = await StartAsync();
        await using var host = app;

        using var known = await ForgotAsync(app, Email);
        using var repeated = await ForgotAsync(app, Email.ToUpperInvariant());
        using var unknown = await ForgotAsync(app, "nobody@example.com");
        using var unknownRepeated = await ForgotAsync(app, "nobody@example.com");

        foreach (var response in new[] { known, repeated, unknown, unknownRepeated })
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(ValidationMessages.ResetCodeRequested, await MessageOfAsync(response));
        }

        var message = Assert.Single(publisher.Messages);
        Assert.Equal(Email, message.To);
    }

    [Fact]
    public async Task Forgot_password_sends_nothing_to_a_deactivated_account()
    {
        var (app, publisher, _) = await StartAsync();
        await using var host = app;
        await app.WithDbAsync(async context =>
        {
            var user = await context.Users.SingleAsync(x => x.Username == Username);
            user.IsActive = false;
            await context.SaveChangesAsync();
        });

        using var response = await ForgotAsync(app, Email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(publisher.Messages);
    }

    [Fact]
    public async Task Code_is_stored_hashed_with_an_expiry()
    {
        var (app, publisher, _) = await StartAsync();
        await using var host = app;

        using var response = await ForgotAsync(app, Email);
        var code = CodeFrom(publisher);

        await app.WithDbAsync(async context =>
        {
            var stored = await context.PasswordResetCodes.SingleAsync();
            Assert.Equal(6, code.Length);
            Assert.DoesNotContain(code, stored.CodeHash);
            Assert.Equal(TimeSpan.FromMinutes(15), stored.ExpiresAt - stored.CreatedAt);
            Assert.Null(stored.UsedAt);
        });
    }

    private static async Task RequestCodesAsync(TestApp app, int count)
    {
        for (var request = 0; request < count; request++)
        {
            ClearLimits(app);
            using var response = await ForgotAsync(app, Email);
        }
    }

    [Fact]
    public async Task No_more_than_ten_codes_are_sent_in_24_hours()
    {
        var (app, publisher, _) = await StartAsync();
        await using var host = app;
        await RequestCodesAsync(app, 10);
        var lastCode = CodeFrom(publisher);

        ClearLimits(app);
        using var capped = await ForgotAsync(app, Email);

        Assert.Equal(HttpStatusCode.OK, capped.StatusCode);
        Assert.Equal(ValidationMessages.ResetCodeRequested, await MessageOfAsync(capped));
        Assert.Equal(10, publisher.Messages.Count);
        await app.WithDbAsync(async context => Assert.Equal(10, await context.PasswordResetCodes.CountAsync()));
        using var reset = await ResetAsync(app, lastCode);
        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
    }

    [Fact]
    public async Task Codes_older_than_24_hours_do_not_count_towards_the_limit()
    {
        var (app, publisher, _) = await StartAsync();
        await using var host = app;
        await RequestCodesAsync(app, 10);
        await app.WithDbAsync(async context =>
        {
            foreach (var code in await context.PasswordResetCodes.ToListAsync())
            {
                code.CreatedAt = DateTime.UtcNow.AddHours(-25);
            }

            await context.SaveChangesAsync();
        });

        await RequestCodesAsync(app, 1);

        Assert.Equal(11, publisher.Messages.Count);
    }

    [Fact]
    public async Task Publisher_failure_gives_the_same_answer()
    {
        var (app, publisher, _) = await StartAsync();
        await using var host = app;
        publisher.Fails = true;

        using var response = await ForgotAsync(app, Email);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(ValidationMessages.ResetCodeRequested, await MessageOfAsync(response));
    }

    [Fact]
    public async Task Reset_changes_the_password_once_and_ends_old_sessions()
    {
        var (app, publisher, token) = await StartAsync();
        await using var host = app;
        using var forgot = await ForgotAsync(app, Email);
        var code = CodeFrom(publisher);

        using var reset = await ResetAsync(app, code);
        using var again = await ResetAsync(app, code, newPassword: "Another789");
        using var oldSession = await app.SendAsync(HttpMethod.Get, "/users/me", token);
        using var oldPassword = await app.LoginAsync(Username, AuthTestHost.NewPassword);
        using var newPassword = await app.LoginAsync(Username, ChangedPassword);

        Assert.Equal(HttpStatusCode.NoContent, reset.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, oldSession.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, oldPassword.StatusCode);
        Assert.Equal(HttpStatusCode.OK, newPassword.StatusCode);
    }

    [Fact]
    public async Task Code_is_cancelled_after_five_wrong_tries()
    {
        var (app, publisher, _) = await StartAsync();
        await using var host = app;
        using var forgot = await ForgotAsync(app, Email);
        var code = CodeFrom(publisher);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var wrong = await ResetAsync(app, WrongCode(code));
            Assert.Equal(ValidationMessages.InvalidResetCode, await DetailOfAsync(wrong));
        }

        ClearLimits(app);
        using var correct = await ResetAsync(app, code);

        Assert.Equal(HttpStatusCode.BadRequest, correct.StatusCode);
    }

    [Fact]
    public async Task Correct_code_works_on_the_fifth_try()
    {
        var (app, publisher, _) = await StartAsync();
        await using var host = app;
        using var forgot = await ForgotAsync(app, Email);
        var code = CodeFrom(publisher);

        for (var attempt = 0; attempt < 4; attempt++)
        {
            using var wrong = await ResetAsync(app, WrongCode(code));
        }

        using var correct = await ResetAsync(app, code);

        Assert.Equal(HttpStatusCode.NoContent, correct.StatusCode);
    }

    [Fact]
    public async Task New_code_replaces_the_old_one()
    {
        var (app, publisher, _) = await StartAsync();
        await using var host = app;
        using var first = await ForgotAsync(app, Email);
        var oldCode = CodeFrom(publisher);

        ClearLimits(app);
        using var second = await ForgotAsync(app, Email);
        var newCode = CodeFrom(publisher);

        await app.WithDbAsync(async context =>
            Assert.Equal(1, await context.PasswordResetCodes.CountAsync(x => x.UsedAt == null)));
        if (oldCode != newCode)
        {
            using var withOld = await ResetAsync(app, oldCode);
            Assert.Equal(HttpStatusCode.BadRequest, withOld.StatusCode);
        }

        using var withNew = await ResetAsync(app, newCode);
        Assert.Equal(HttpStatusCode.NoContent, withNew.StatusCode);
    }

    [Fact]
    public async Task Expired_code_and_unknown_email_give_the_same_error()
    {
        var (app, publisher, _) = await StartAsync();
        await using var host = app;
        using var forgot = await ForgotAsync(app, Email);
        var code = CodeFrom(publisher);
        await app.WithDbAsync(async context =>
        {
            var stored = await context.PasswordResetCodes.SingleAsync();
            stored.ExpiresAt = DateTime.UtcNow.AddMinutes(-1);
            await context.SaveChangesAsync();
        });

        using var expired = await ResetAsync(app, code);
        using var unknown = await ResetAsync(app, code, email: "nobody@example.com");

        Assert.Equal(ValidationMessages.InvalidResetCode, await DetailOfAsync(expired));
        Assert.Equal(ValidationMessages.InvalidResetCode, await DetailOfAsync(unknown));
    }

    [Fact]
    public async Task Invalid_reset_input_is_reported_per_field()
    {
        var (app, _, _) = await StartAsync();
        await using var host = app;

        using var response = await ResetAsync(app, "12a", newPassword: "short", confirmPassword: "other");
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");

        Assert.Equal(ValidationMessages.ResetCodeFormat, errors.GetProperty("code")[0].GetString());
        Assert.Equal(ValidationMessages.Password, errors.GetProperty("newPassword")[0].GetString());
        Assert.Equal(ValidationMessages.PasswordsDoNotMatch, errors.GetProperty("confirmPassword")[0].GetString());
    }
}
