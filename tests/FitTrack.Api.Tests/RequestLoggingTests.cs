using FitTrack.Api.Exceptions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace FitTrack.Api.Tests;

public class RequestLoggingTests
{
    private static void MapEndpoints(WebApplication app)
    {
        app.MapGet("/test/ok", () => "ok");
        app.MapGet("/test/missing", IResult () => throw new NotFoundException("Nema ga."));
    }

    private static IEnumerable<LogEntry> RequestLines(TestApp app) =>
        app.Logs.Entries.Where(e => e.Category.EndsWith("RequestLoggingMiddleware") && e.Level == LogLevel.Information);

    [Fact]
    public async Task Request_line_contains_method_path_status_duration_and_request_id()
    {
        await using var app = await TestApp.StartAsync(MapEndpoints);

        await app.Client.GetAsync("/test/ok");

        var line = Assert.Single(RequestLines(app)).Message;
        Assert.Contains("HTTP GET /test/ok responded 200 in ", line);
        Assert.Contains(" ms (request ", line);
    }

    [Fact]
    public async Task Logged_status_is_the_one_the_exception_middleware_produced()
    {
        await using var app = await TestApp.StartAsync(MapEndpoints);

        await app.Client.GetAsync("/test/missing");

        Assert.Contains("responded 404 in ", Assert.Single(RequestLines(app)).Message);
    }

    [Fact]
    public async Task Query_string_is_never_logged()
    {
        await using var app = await TestApp.StartAsync(MapEndpoints);

        await app.Client.GetAsync("/test/ok?access_token=very-secret-token");

        Assert.DoesNotContain(app.Logs.Entries, e => e.Message.Contains("very-secret-token"));
    }

    [Fact]
    public async Task Health_requests_are_not_logged_at_information_level()
    {
        await using var app = await TestApp.StartAsync(MapEndpoints);

        await app.Client.GetAsync("/health");

        Assert.Empty(RequestLines(app));
    }
}
