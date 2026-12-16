using System.Net;
using FitTrack.Api.Options;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Tests;

public class CorsAndSwaggerTests
{
    private const string AllowedOrigin = "http://allowed.test";
    private const string SwaggerJsonPath = "/swagger/v1/swagger.json";
    private const string CorsHeader = "Access-Control-Allow-Origin";

    private static Dictionary<string, string?> ConfigurationWithOrigins(string origins)
    {
        var values = TestConfiguration.Valid();
        values["CORS_ALLOWED_ORIGINS"] = origins;
        return values;
    }

    private static async Task<HttpResponseMessage> GetWithOriginAsync(TestApp app, string origin)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("Origin", origin);
        return await app.Client.SendAsync(request);
    }

    [Fact]
    public async Task Listed_origin_receives_the_cors_header()
    {
        await using var app = await TestApp.StartAsync(configuration: ConfigurationWithOrigins($"{AllowedOrigin},http://other.test"));

        using var response = await GetWithOriginAsync(app, AllowedOrigin);

        Assert.Equal(AllowedOrigin, Assert.Single(response.Headers.GetValues(CorsHeader)));
    }

    [Fact]
    public async Task Error_responses_keep_the_cors_header_so_a_browser_client_can_read_them()
    {
        await using var app = await TestApp.StartAsync(
            mapEndpoints: web => web.MapGet("/throw/notfound", Microsoft.AspNetCore.Http.IResult () => throw new FitTrack.Api.Exceptions.NotFoundException("Nema ga.")),
            configuration: ConfigurationWithOrigins(AllowedOrigin));
        using var request = new HttpRequestMessage(HttpMethod.Get, "/throw/notfound");
        request.Headers.Add("Origin", AllowedOrigin);

        using var thrown = await app.Client.SendAsync(request);
        using var unknownRoute = await app.Client.SendAsync(new HttpRequestMessage(HttpMethod.Get, "/no/such/route")
        {
            Headers = { { "Origin", AllowedOrigin } },
        });

        Assert.Equal(HttpStatusCode.NotFound, thrown.StatusCode);
        Assert.Equal(AllowedOrigin, Assert.Single(thrown.Headers.GetValues(CorsHeader)));
        Assert.Equal(AllowedOrigin, Assert.Single(unknownRoute.Headers.GetValues(CorsHeader)));
    }

    [Fact]
    public async Task Unlisted_origin_receives_no_cors_header()
    {
        await using var app = await TestApp.StartAsync(configuration: ConfigurationWithOrigins(AllowedOrigin));

        using var response = await GetWithOriginAsync(app, "http://evil.test");

        Assert.False(response.Headers.Contains(CorsHeader));
    }

    private static CorsOptions ResolveCorsOptions(string origins)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(ConfigurationWithOrigins(origins)).Build();
        using var provider = new ServiceCollection().AddFitTrackOptions(configuration).BuildServiceProvider();
        return provider.GetRequiredService<IOptions<CorsOptions>>().Value;
    }

    [Theory]
    [InlineData("http://localhost:5000")]
    [InlineData("http://localhost:5000,http://10.0.2.2:5000")]
    [InlineData("http://localhost:5000, http://10.0.2.2:5000")]
    [InlineData("https://example.com")]
    public void Explicit_origins_are_accepted(string origins)
    {
        var options = ResolveCorsOptions(origins);

        Assert.NotEmpty(options.GetOrigins());
        Assert.All(options.GetOrigins(), origin => Assert.DoesNotContain(' ', origin));
    }

    [Theory]
    [InlineData("*")]
    [InlineData("localhost:5000")]
    [InlineData("http://localhost:5000/")]
    [InlineData("http://localhost:5000/path")]
    [InlineData("ftp://localhost:5000")]
    [InlineData("http://localhost:5000,*")]
    [InlineData(",")]
    public void Wildcards_paths_and_other_non_origins_are_refused(string origins)
    {
        Assert.Throws<OptionsValidationException>(() => ResolveCorsOptions(origins));
    }

    [Fact]
    public async Task Swagger_is_served_in_development()
    {
        await using var app = await TestApp.StartAsync(environment: "Development");

        using var response = await app.Client.GetAsync(SwaggerJsonPath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("openapi", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(SwaggerJsonPath)]
    [InlineData("/swagger")]
    [InlineData("/swagger/index.html")]
    public async Task Swagger_is_not_served_in_production(string path)
    {
        await using var app = await TestApp.StartAsync(environment: "Production");

        using var response = await app.Client.GetAsync(path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
