using System.Text.Json;
using FitTrack.Api.Constants;
using FitTrack.Api.Exceptions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace FitTrack.Api.Tests;

public class ExceptionHandlingTests
{
    private const string ProblemJson = "application/problem+json";
    private const string InternalSecret = "connection string with internal secret";

    private static IResult Throw(Exception exception) => throw exception;

    private static void MapThrowingEndpoints(WebApplication app)
    {
        app.MapGet("/throw/notfound", () => Throw(new NotFoundException("Plan nije pronađen.")));
        app.MapGet("/throw/forbidden", () => Throw(new ForbiddenException("Možete mijenjati samo vlastite planove.")));
        app.MapGet("/throw/business", () => Throw(new BusinessException("Plan se ne može obrisati.")));
        app.MapGet("/throw/conflict", () => Throw(new ConflictException("Plan je već kupljen.")));
        app.MapGet("/throw/business-fields", () => Throw(new BusinessException(
            "Podaci nisu ispravni.",
            new Dictionary<string, string[]> { ["Email"] = ["E-mail nije u ispravnom formatu."] })));
        app.MapGet("/throw/conflict-fields", () => Throw(new ConflictException(
            "Korisnik već postoji.",
            new Dictionary<string, string[]> { ["Username"] = ["Korisničko ime je zauzeto."] })));
        app.MapGet("/throw/too-large", () => Throw(new BadHttpRequestException("Request body too large.", StatusCodes.Status413PayloadTooLarge)));
        app.MapGet("/throw/unexpected", () => Throw(new InvalidOperationException(InternalSecret)));
    }

    private static async Task<(HttpResponseMessage Response, JsonElement Body)> GetProblemAsync(TestApp app, string path)
    {
        var response = await app.Client.GetAsync(path);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        return (response, body);
    }

    [Theory]
    [InlineData("/throw/notfound", 404, "Plan nije pronađen.", ErrorMessages.NotFound)]
    [InlineData("/throw/forbidden", 403, "Možete mijenjati samo vlastite planove.", ErrorMessages.Forbidden)]
    [InlineData("/throw/business", 400, "Plan se ne može obrisati.", ErrorMessages.BadRequest)]
    [InlineData("/throw/conflict", 409, "Plan je već kupljen.", ErrorMessages.Conflict)]
    public async Task Each_custom_exception_maps_to_its_status_with_its_own_message(
        string path, int status, string detail, string title)
    {
        await using var app = await TestApp.StartAsync(MapThrowingEndpoints);

        var (response, body) = await GetProblemAsync(app, path);

        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(status, body.GetProperty("status").GetInt32());
        Assert.Equal(title, body.GetProperty("title").GetString());
        Assert.Equal(detail, body.GetProperty("detail").GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("traceId").GetString()));
        Assert.False(body.TryGetProperty("errors", out _));
    }

    [Theory]
    [InlineData("/throw/business-fields", 400, "Email", "E-mail nije u ispravnom formatu.")]
    [InlineData("/throw/conflict-fields", 409, "Username", "Korisničko ime je zauzeto.")]
    public async Task Field_errors_are_returned_as_field_to_messages(string path, int status, string field, string message)
    {
        await using var app = await TestApp.StartAsync(MapThrowingEndpoints);

        var (response, body) = await GetProblemAsync(app, path);

        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
        var messages = body.GetProperty("errors").GetProperty(field).EnumerateArray().Select(m => m.GetString()).ToList();
        Assert.Equal([message], messages);
    }

    [Fact]
    public async Task Unexpected_exception_returns_a_generic_500_and_leaks_nothing()
    {
        await using var app = await TestApp.StartAsync(MapThrowingEndpoints);

        var (response, body) = await GetProblemAsync(app, "/throw/unexpected");
        var raw = body.GetRawText();

        Assert.Equal(500, (int)response.StatusCode);
        Assert.Equal(ErrorMessages.Unexpected, body.GetProperty("title").GetString());
        Assert.DoesNotContain(InternalSecret, raw);
        Assert.DoesNotContain("InvalidOperationException", raw);
        Assert.DoesNotContain(" at ", raw);
        Assert.DoesNotContain("stackTrace", raw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Unexpected_exception_is_logged_with_its_details()
    {
        await using var app = await TestApp.StartAsync(MapThrowingEndpoints);

        await app.Client.GetAsync("/throw/unexpected");

        var entry = Assert.Single(app.Logs.Entries, e => e.Level == LogLevel.Error);
        Assert.IsType<InvalidOperationException>(entry.Exception);
        Assert.Equal(InternalSecret, entry.Exception.Message);
    }

    [Fact]
    public async Task Expected_exception_is_logged_without_an_error_entry()
    {
        await using var app = await TestApp.StartAsync(MapThrowingEndpoints);

        await app.Client.GetAsync("/throw/notfound");

        Assert.DoesNotContain(app.Logs.Entries, e => e.Level >= LogLevel.Error);
        Assert.Contains(app.Logs.Entries, e => e.Message.Contains("rejected with 404"));
    }

    [Fact]
    public async Task Unknown_route_returns_a_problem_details_404()
    {
        await using var app = await TestApp.StartAsync(MapThrowingEndpoints);

        var (response, body) = await GetProblemAsync(app, "/no/such/route");

        Assert.Equal(404, (int)response.StatusCode);
        Assert.Equal(ProblemJson, response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(ErrorMessages.NotFound, body.GetProperty("title").GetString());
        Assert.False(string.IsNullOrEmpty(body.GetProperty("traceId").GetString()));
    }

    [Fact]
    public async Task A_request_refused_by_the_server_keeps_its_status_and_leaks_nothing()
    {
        await using var app = await TestApp.StartAsync(MapThrowingEndpoints);

        var (response, body) = await GetProblemAsync(app, "/throw/too-large");

        Assert.Equal(413, (int)response.StatusCode);
        Assert.Equal(ErrorMessages.PayloadTooLarge, body.GetProperty("title").GetString());
        Assert.False(body.TryGetProperty("detail", out _));
        Assert.DoesNotContain(app.Logs.Entries, entry => entry.Level >= LogLevel.Error);
    }
}
