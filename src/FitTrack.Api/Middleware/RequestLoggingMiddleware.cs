using System.Diagnostics;
using FitTrack.Api.Constants;

namespace FitTrack.Api.Middleware;

// Logs one line per request. Only the path is logged, never the query string, because
// SignalR sends its access token there.
public sealed class RequestLoggingMiddleware(RequestDelegate next, ILogger<RequestLoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        using var scope = logger.BeginScope(new Dictionary<string, object> { ["RequestId"] = context.TraceIdentifier });
        var stopwatch = Stopwatch.StartNew();

        try
        {
            await next(context);
        }
        finally
        {
            stopwatch.Stop();

            // The Docker healthcheck calls /health every few seconds, so it is logged at Debug only.
            var level = context.Request.Path.Equals(ApiRoutes.Health, StringComparison.OrdinalIgnoreCase)
                ? LogLevel.Debug
                : LogLevel.Information;

            logger.Log(
                level,
                "HTTP {Method} {Path} responded {StatusCode} in {ElapsedMs} ms (request {RequestId})",
                context.Request.Method,
                context.Request.Path.Value,
                context.Response.StatusCode,
                stopwatch.ElapsedMilliseconds,
                context.TraceIdentifier);
        }
    }
}
