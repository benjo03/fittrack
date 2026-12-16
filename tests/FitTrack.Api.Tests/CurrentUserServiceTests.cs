using System.Security.Claims;
using FitTrack.Api.Services.CurrentUser;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;

namespace FitTrack.Api.Tests;

public class CurrentUserServiceTests
{
    private static CurrentUserService CreateService(ClaimsPrincipal? principal)
    {
        var accessor = new HttpContextAccessor
        {
            HttpContext = principal is null ? null : new DefaultHttpContext { User = principal },
        };
        return new CurrentUserService(accessor);
    }

    private static ClaimsPrincipal Authenticated(params Claim[] claims) =>
        new(new ClaimsIdentity(claims, authenticationType: "test"));

    [Fact]
    public void Without_a_http_context_nobody_is_authenticated()
    {
        var service = CreateService(null);

        Assert.False(service.IsAuthenticated);
        Assert.Null(service.Role);
        Assert.False(service.IsInRole("Trainer"));
        Assert.Throws<InvalidOperationException>(() => service.UserId);
    }

    [Fact]
    public void Anonymous_principal_is_not_authenticated()
    {
        var service = CreateService(new ClaimsPrincipal(new ClaimsIdentity()));

        Assert.False(service.IsAuthenticated);
        Assert.Throws<InvalidOperationException>(() => service.UserId);
    }

    [Fact]
    public void Id_and_role_come_from_the_token_claims()
    {
        var service = CreateService(Authenticated(
            new Claim(ClaimTypes.NameIdentifier, "42"),
            new Claim(ClaimTypes.Role, "Trainer")));

        Assert.True(service.IsAuthenticated);
        Assert.Equal(42, service.UserId);
        Assert.Equal("Trainer", service.Role);
        Assert.True(service.IsInRole("Trainer"));
        Assert.False(service.IsInRole("Admin"));
    }

    [Fact]
    public void Malformed_id_claim_is_refused()
    {
        var service = CreateService(Authenticated(new Claim(ClaimTypes.NameIdentifier, "not-a-number")));

        Assert.Throws<InvalidOperationException>(() => service.UserId);
    }

    [Fact]
    public async Task Service_and_memory_cache_are_registered_and_the_service_is_scoped()
    {
        await using var app = await TestApp.StartAsync();

        using var firstScope = app.Services.CreateScope();
        using var secondScope = app.Services.CreateScope();
        var first = firstScope.ServiceProvider.GetRequiredService<ICurrentUserService>();
        var firstAgain = firstScope.ServiceProvider.GetRequiredService<ICurrentUserService>();
        var second = secondScope.ServiceProvider.GetRequiredService<ICurrentUserService>();

        Assert.Same(first, firstAgain);
        Assert.NotSame(first, second);
        Assert.NotNull(app.Services.GetRequiredService<IMemoryCache>());
    }
}
