using System.Globalization;
using System.Security.Claims;
using FitTrack.Api.Constants;
using FitTrack.Api.Options;
using FitTrack.Api.Services.Users;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace FitTrack.Api.Services.Auth;

public static class AuthRegistration
{
    public static IServiceCollection AddFitTrackAuth(this IServiceCollection services)
    {
        services.AddSingleton<IPasswordService, PasswordService>();
        services.AddSingleton<ITokenService, TokenService>();
        services.AddScoped<ITokenStateService, TokenStateService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddSingleton<PasswordResetLimiter>();
        services.AddScoped<IPasswordResetService, PasswordResetService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IAdminUserService, AdminUserService>();

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((bearer, jwt) => Configure(bearer, jwt.Value));
        services.AddAuthorization();

        return services;
    }

    private static void Configure(JwtBearerOptions bearer, JwtOptions jwt)
    {
        bearer.MapInboundClaims = false;
        // Otherwise a 401 describes what was wrong with the token in the WWW-Authenticate header.
        bearer.IncludeErrorDetails = false;
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = TokenService.CreateSigningKey(jwt.Key),
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateLifetime = true,
            RequireExpirationTime = true,
            ClockSkew = TimeSpan.FromSeconds(AuthConstants.ClockSkewSeconds),
            NameClaimType = ClaimTypes.NameIdentifier,
            RoleClaimType = ClaimTypes.Role,
        };
        bearer.Events = new JwtBearerEvents
        {
            OnMessageReceived = ReadHubToken,
            OnTokenValidated = CheckTokenStateAsync,
        };
    }

    // Browsers cannot set headers on a WebSocket, so SignalR sends the token in the query string.
    private static Task ReadHubToken(MessageReceivedContext context)
    {
        var token = context.Request.Query[AuthConstants.HubAccessTokenParameter];
        if (!string.IsNullOrEmpty(token) && context.HttpContext.Request.Path.StartsWithSegments(ApiRoutes.Hubs))
        {
            context.Token = token;
        }

        return Task.CompletedTask;
    }

    private static async Task CheckTokenStateAsync(TokenValidatedContext context)
    {
        var tokenState = context.HttpContext.RequestServices.GetRequiredService<ITokenStateService>();
        var idClaim = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
        var versionClaim = context.Principal?.FindFirstValue(AuthConstants.TokenVersionClaim);

        if (!int.TryParse(idClaim, CultureInfo.InvariantCulture, out var userId)
            || !int.TryParse(versionClaim, CultureInfo.InvariantCulture, out var version)
            || !await tokenState.IsCurrentAsync(userId, version, context.HttpContext.RequestAborted))
        {
            context.Fail("The token is no longer valid.");
        }
    }
}
