using System.Net;
using System.Net.Http.Json;
using System.Reflection;
using FitTrack.Api.Constants;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Entities.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Tests;

public class AuthEndpointTests
{
    [Fact]
    public async Task Register_ignores_a_role_in_the_body()
    {
        await using var app = await AuthTestHost.StartAsync();
        var body = AuthTestHost.Registration("intruder");
        body["role"] = AppRoles.Admin;
        body["roleId"] = 1;

        using var response = await app.Client.PostAsJsonAsync("/auth/register/client", body);
        var json = await response.ReadJsonAsync();

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(AppRoles.Client, json.GetProperty("user").GetProperty("role").GetString());
        Assert.False(json.GetProperty("user").TryGetProperty("id", out _));
    }

    [Fact]
    public async Task Trainer_registration_creates_one_pending_verification()
    {
        await using var app = await AuthTestHost.StartAsync();

        await app.RegisterAsync("coach", "trainer");

        await app.WithDbAsync(async context =>
        {
            var verification = await context.TrainerVerifications.SingleAsync();
            Assert.Equal(TrainerVerificationStatus.Pending, verification.Status);
        });
    }

    [Fact]
    public async Task Taken_username_and_email_give_409_with_field_messages()
    {
        await using var app = await AuthTestHost.StartAsync();
        await app.RegisterAsync("amar");

        using var response = await app.Client.PostAsJsonAsync("/auth/register/client", AuthTestHost.Registration("amar"));
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(ValidationMessages.UsernameTaken, errors.GetProperty("username")[0].GetString());
        Assert.Equal(ValidationMessages.EmailTaken, errors.GetProperty("email")[0].GetString());
    }

    [Fact]
    public async Task Login_accepts_a_short_password_that_registration_rejects()
    {
        await using var app = await AuthTestHost.StartAsync();

        using var rejected = await app.Client.PostAsJsonAsync("/auth/register/client", AuthTestHost.Registration("short", "test"));
        Assert.Equal(HttpStatusCode.BadRequest, rejected.StatusCode);
        var errors = (await rejected.ReadJsonAsync()).GetProperty("errors");
        Assert.Equal(ValidationMessages.Password, errors.GetProperty("password")[0].GetString());

        // Stands for a seeded account, which is written without the registration rules.
        await app.RegisterAsync("seeded");
        await app.WithDbAsync(async context =>
        {
            var user = await context.Users.SingleAsync();
            var hashed = new FitTrack.Api.Services.Auth.PasswordService().Hash("test");
            user.PasswordHash = hashed.Hash;
            user.PasswordSalt = hashed.Salt;
            await context.SaveChangesAsync();
        });

        using var login = await app.LoginAsync("seeded", "test");

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task Login_fields_have_maximum_lengths()
    {
        await using var app = await AuthTestHost.StartAsync();
        var tooLongName = new string('a', ValidationRules.UsernameMaxLength + 1);
        var tooLongPassword = new string('a', ValidationRules.PasswordMaxLength + 1);

        using var response = await app.LoginAsync(tooLongName, tooLongPassword);
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ValidationMessages.UsernameTooLong, errors.GetProperty("username")[0].GetString());
        Assert.Equal(ValidationMessages.PasswordTooLong, errors.GetProperty("password")[0].GetString());
    }

    [Fact]
    public async Task Current_password_has_a_maximum_length()
    {
        await using var app = await AuthTestHost.StartAsync();
        var token = await app.RegisterAsync("amar");
        var tooLong = new string('a', ValidationRules.PasswordMaxLength + 1);

        using var response = await app.SendAsync(HttpMethod.Put, "/users/me/password", token,
            new { currentPassword = tooLong, newPassword = "Another123", confirmPassword = "Another123" });
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ValidationMessages.PasswordTooLong, errors.GetProperty("currentPassword")[0].GetString());
    }

    [Fact]
    public async Task A_message_shared_by_two_attributes_is_reported_once()
    {
        await using var app = await AuthTestHost.StartAsync();
        var body = AuthTestHost.Registration("amar");
        body["username"] = "!";

        using var response = await app.Client.PostAsJsonAsync("/auth/register/client", body);
        var messages = (await response.ReadJsonAsync()).GetProperty("errors").GetProperty("username");

        Assert.Equal(ValidationMessages.Username, Assert.Single(messages.EnumerateArray()).GetString());
    }

    [Theory]
    [InlineData("amar", "Wrong1234")]
    [InlineData("nobody", "Secret123")]
    public async Task Wrong_credentials_give_one_and_the_same_message(string username, string password)
    {
        await using var app = await AuthTestHost.StartAsync();
        await app.RegisterAsync("amar");

        using var response = await app.LoginAsync(username, password);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ValidationMessages.WrongCredentials, (await response.ReadJsonAsync()).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Inactive_user_cannot_log_in()
    {
        await using var app = await AuthTestHost.StartAsync();
        await app.RegisterAsync("amar");
        await app.WithDbAsync(async context =>
        {
            (await context.Users.SingleAsync()).IsActive = false;
            await context.SaveChangesAsync();
        });

        using var response = await app.LoginAsync("amar", AuthTestHost.NewPassword);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Logout_makes_the_same_token_return_401()
    {
        await using var app = await AuthTestHost.StartAsync();
        var token = await app.RegisterAsync("amar");

        using var before = await app.SendAsync(HttpMethod.Get, "/users/me", token);
        using var logout = await app.SendAsync(HttpMethod.Post, "/auth/logout", token);
        using var after = await app.SendAsync(HttpMethod.Get, "/users/me", token);

        Assert.Equal(HttpStatusCode.OK, before.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, after.StatusCode);
        Assert.Equal(ErrorMessages.Unauthorized, (await after.ReadJsonAsync()).GetProperty("title").GetString());
    }

    [Fact]
    public async Task Password_change_needs_the_current_password_and_kills_the_old_token()
    {
        await using var app = await AuthTestHost.StartAsync();
        var oldToken = await app.RegisterAsync("amar");

        using var refused = await app.SendAsync(HttpMethod.Put, "/users/me/password", oldToken,
            new { currentPassword = "Wrong1234", newPassword = "Another123", confirmPassword = "Another123" });
        using var changed = await app.SendAsync(HttpMethod.Put, "/users/me/password", oldToken,
            new { currentPassword = AuthTestHost.NewPassword, newPassword = "Another123", confirmPassword = "Another123" });
        var newToken = (await changed.ReadJsonAsync()).GetProperty("token").GetString();
        using var withOld = await app.SendAsync(HttpMethod.Get, "/users/me", oldToken);
        using var withNew = await app.SendAsync(HttpMethod.Get, "/users/me", newToken);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, withOld.StatusCode);
        Assert.Equal(HttpStatusCode.OK, withNew.StatusCode);
    }

    [Fact]
    public async Task Expired_foreign_and_wrongly_addressed_tokens_give_401()
    {
        await using var app = await AuthTestHost.StartAsync();
        await app.RegisterAsync("amar");
        var id = await app.UserIdAsync("amar");
        var later = DateTime.UtcNow.AddHours(1);

        var valid = AuthTestHost.CraftToken(id, later);
        var bad = new[]
        {
            AuthTestHost.CraftToken(id, DateTime.UtcNow.AddHours(-1)),
            AuthTestHost.CraftToken(id, later, key: new string('x', 64)),
            AuthTestHost.CraftToken(id, later, issuer: "someone-else"),
            AuthTestHost.CraftToken(id, later, audience: "someone-else"),
        };

        using var accepted = await app.SendAsync(HttpMethod.Get, "/users/me", valid);
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
        foreach (var token in bad)
        {
            using var response = await app.SendAsync(HttpMethod.Get, "/users/me", token);
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            var challenge = Assert.Single(response.Headers.WwwAuthenticate);
            Assert.DoesNotContain("error_description", challenge.Parameter ?? string.Empty);
        }
    }

    [Fact]
    public async Task Query_string_token_is_read_only_on_hub_paths()
    {
        await using var app = await AuthTestHost.StartAsync(web =>
        {
            web.MapGet("/hubs/probe", () => "ok").RequireAuthorization();
            web.MapGet("/probe", () => "ok").RequireAuthorization();
        });
        var token = await app.RegisterAsync("amar");

        using var hub = await app.Client.GetAsync($"/hubs/probe?access_token={token}");
        using var other = await app.Client.GetAsync($"/probe?access_token={token}");

        Assert.Equal(HttpStatusCode.OK, hub.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, other.StatusCode);
    }

    [Fact]
    public async Task Invalid_profile_values_are_reported_per_field()
    {
        await using var app = await AuthTestHost.StartAsync();
        var token = await app.RegisterAsync("amar");

        using var response = await app.SendAsync(HttpMethod.Put, "/users/me", token, new
        {
            firstName = "",
            lastName = "Test",
            email = "amar@",
            phoneNumber = "abc",
            dateOfBirth = DateOnly.FromDateTime(DateTime.UtcNow),
            heightCm = 20,
        });
        var errors = (await response.ReadJsonAsync()).GetProperty("errors");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ValidationMessages.Required, errors.GetProperty("firstName")[0].GetString());
        Assert.Equal(ValidationMessages.Email, errors.GetProperty("email")[0].GetString());
        Assert.Equal(ValidationMessages.Phone, errors.GetProperty("phoneNumber")[0].GetString());
        Assert.Equal(ValidationMessages.BirthDate, errors.GetProperty("dateOfBirth")[0].GetString());
        Assert.Equal(ValidationMessages.Height, errors.GetProperty("heightCm")[0].GetString());
    }

    [Fact]
    public async Task Unreadable_value_names_the_field_without_internal_details()
    {
        await using var app = await AuthTestHost.StartAsync();
        var token = await app.RegisterAsync("amar");

        using var response = await app.SendAsync(HttpMethod.Put, "/users/me", token,
            new { firstName = "A", lastName = "B", email = "a@b.ba", gender = "Robot" });
        var text = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ValidationMessages.InvalidValue, (await response.ReadJsonAsync()).GetProperty("errors").GetProperty("gender")[0].GetString());
        Assert.DoesNotContain("FitTrack", text);
        Assert.DoesNotContain("System.", text);
    }

    [Fact]
    public async Task Profile_update_is_saved_for_the_token_owner_only()
    {
        await using var app = await AuthTestHost.StartAsync();
        var token = await app.RegisterAsync("amar");
        await app.RegisterAsync("other");

        using var response = await app.SendAsync(HttpMethod.Put, "/users/me", token,
            new { firstName = "Novo", lastName = "Ime", email = "amar@example.com", gender = "Female", heightCm = 170 });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await app.WithDbAsync(async context =>
        {
            Assert.Equal("Novo", (await context.Users.SingleAsync(user => user.Username == "amar")).FirstName);
            Assert.Equal("Amar", (await context.Users.SingleAsync(user => user.Username == "other")).FirstName);
        });
    }

    [Fact]
    public async Task Role_seeder_is_idempotent_and_matches_AppRoles()
    {
        await using var app = await AuthTestHost.StartAsync();

        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));

        await app.WithDbAsync(async context =>
        {
            var names = await context.Roles.Select(role => role.Name).ToListAsync();
            Assert.Equal(AppRoles.All.Order(), names.Order());
        });
    }

    [Fact]
    public async Task Startup_fails_when_the_jwt_key_is_too_short()
    {
        var configuration = TestConfiguration.Valid();
        configuration["JWT_KEY"] = new string('k', FitTrack.Api.Options.JwtOptions.MinKeyLength - 1);

        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => TestApp.StartAsync(configuration: configuration));

        Assert.Contains("Key", exception.Message);
    }

    [Fact]
    public void Every_controller_requires_authorization_and_only_entry_endpoints_are_anonymous()
    {
        var controllers = typeof(Program).Assembly.GetTypes()
            .Where(type => typeof(ControllerBase).IsAssignableFrom(type) && !type.IsAbstract)
            .ToList();

        Assert.All(controllers, controller =>
        {
            Assert.NotNull(controller.GetCustomAttribute<AuthorizeAttribute>());
            Assert.Null(controller.GetCustomAttribute<AllowAnonymousAttribute>());
        });
        var anonymous = controllers
            .SelectMany(controller => controller.GetMethods())
            .Where(method => method.GetCustomAttribute<AllowAnonymousAttribute>() is not null)
            .Select(method => method.Name)
            .Order();
        Assert.Equal(["ForgotPassword", "Login", "Receive", "RegisterClient", "RegisterTrainer", "ResetPassword"], anonymous);
    }
}
