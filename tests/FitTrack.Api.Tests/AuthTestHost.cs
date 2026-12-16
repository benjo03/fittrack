using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using FitTrack.Api.Data.Seeding;
using FitTrack.Api.Services.Auth;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FitTrack.Api.Tests;

// Helpers for tests that call the real auth endpoints against an in-memory database.
internal static class AuthTestHost
{
    public const string NewPassword = "Secret123";

    public static async Task<TestApp> StartAsync(Action<WebApplication>? mapEndpoints = null)
    {
        var app = await TestApp.StartAsync(mapEndpoints);
        await app.WithDbAsync(context => RoleSeeder.SeedAsync(context, CancellationToken.None));
        return app;
    }

    public static async Task WithDbAsync(this TestApp app, Func<FitTrackDbContext, Task> action)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<FitTrackDbContext>());
    }

    public static Dictionary<string, object?> Registration(string username, string password = NewPassword) => new()
    {
        ["username"] = username,
        ["email"] = $"{username}@example.com",
        ["password"] = password,
        ["confirmPassword"] = password,
        ["firstName"] = "Amar",
        ["lastName"] = "Test",
        ["bio"] = "Trener s iskustvom.",
    };

    public static async Task<string> RegisterAsync(this TestApp app, string username, string kind = "client")
    {
        using var response = await app.Client.PostAsJsonAsync($"/auth/register/{kind}", Registration(username));
        response.EnsureSuccessStatusCode();
        return (await response.ReadJsonAsync()).GetProperty("token").GetString()!;
    }

    public static Task<HttpResponseMessage> LoginAsync(this TestApp app, string username, string password) =>
        app.Client.PostAsJsonAsync("/auth/login", new { username, password });

    public static async Task<HttpResponseMessage> SendAsync(
        this TestApp app,
        HttpMethod method,
        string path,
        string? token,
        object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await app.Client.SendAsync(request);
    }

    public static async Task<JsonElement> ReadJsonAsync(this HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    // Builds a token by hand, so single properties can be made wrong.
    public static string CraftToken(
        int userId,
        DateTime expiresAt,
        string? key = null,
        string issuer = "issuer",
        string audience = "audience")
    {
        var values = TestConfiguration.Valid();
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            IssuedAt = expiresAt.AddHours(-1),
            NotBefore = expiresAt.AddHours(-1),
            Expires = expiresAt,
            Subject = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                new Claim(ClaimTypes.Role, AppRoles.Client),
                new Claim(AuthConstants.TokenVersionClaim, "0"),
            ]),
            SigningCredentials = new SigningCredentials(
                TokenService.CreateSigningKey(key ?? values["JWT_KEY"]!),
                SecurityAlgorithms.HmacSha256),
        });
    }

    public static async Task<int> UserIdAsync(this TestApp app, string username)
    {
        var id = 0;
        await app.WithDbAsync(async context =>
            id = await context.Users.Where(user => user.Username == username).Select(user => user.Id).SingleAsync());
        return id;
    }
}
