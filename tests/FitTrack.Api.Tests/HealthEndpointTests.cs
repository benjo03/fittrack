using System.Net;
using FitTrack.Api.Constants;
using FitTrack.Api.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace FitTrack.Api.Tests;

public class HealthEndpointTests
{
    private static WebApplicationFactory<Program> CreateFactory(Dictionary<string, string?> values) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(host =>
        {
            host.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(values));
            // The tests never have a SQL Server, so the startup migration service is taken out of the host.
            host.ConfigureServices(services =>
            {
                var migration = services.Single(descriptor =>
                    descriptor.ServiceType == typeof(IHostedService)
                    && descriptor.ImplementationType == typeof(DatabaseMigrationService));
                services.Remove(migration);
            });
        });

    [Fact]
    public async Task Health_returns_healthy_without_a_token()
    {
        using var factory = CreateFactory(TestConfiguration.Valid());
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(ApiRoutes.Health);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public void Api_refuses_to_start_when_a_required_value_is_missing()
    {
        var values = TestConfiguration.Valid();
        values["JWT_ISSUER"] = string.Empty;
        using var factory = CreateFactory(values);

        Assert.Throws<Microsoft.Extensions.Options.OptionsValidationException>(() => factory.CreateClient());
    }
}
