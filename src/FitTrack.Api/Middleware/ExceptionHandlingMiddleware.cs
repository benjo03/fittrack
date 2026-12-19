using FitTrack.Api.Constants;
using FitTrack.Api.Exceptions;

namespace FitTrack.Api.Middleware;

// The single place where exceptions become HTTP responses. The client only ever receives the
// message of an AppException; everything else is logged and answered with a generic text.
public sealed class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public const string TraceIdKey = "traceId";

    // Not an official status code, but the common convention for a client that closed the connection.
    private const int ClientClosedRequestStatusCode = 499;

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            logger.LogDebug("Request {Method} {Path} was cancelled by the client", context.Request.Method, context.Request.Path);
            context.Response.StatusCode = ClientClosedRequestStatusCode;
        }
        catch (Exception exception) when (!context.Response.HasStarted)
        {
            await WriteProblemAsync(context, exception);
        }
    }

    private async Task WriteProblemAsync(HttpContext context, Exception exception)
    {
        var statusCode = exception switch
        {
            NotFoundException => StatusCodes.Status404NotFound,
            ForbiddenException => StatusCodes.Status403Forbidden,
            BusinessException => StatusCodes.Status400BadRequest,
            ConflictException => StatusCodes.Status409Conflict,
            BadHttpRequestException badRequest => badRequest.StatusCode,
            _ => StatusCodes.Status500InternalServerError,
        };

        string? detail = null;
        IReadOnlyDictionary<string, string[]>? errors = null;

        if (exception is AppException appException)
        {
            detail = appException.Message;
            errors = appException.Errors;
            logger.LogInformation(
                "Request {Method} {Path} rejected with {StatusCode}: {Message}",
                context.Request.Method,
                context.Request.Path,
                statusCode,
                appException.Message);
        }
        else if (exception is BadHttpRequestException)
        {
            // The server itself refused the request, for example a body above the size limit. Not a fault of the API.
            logger.LogInformation(
                "Request {Method} {Path} rejected by the server with {StatusCode}: {Message}",
                context.Request.Method,
                context.Request.Path,
                statusCode,
                exception.Message);
        }
        else
        {
            logger.LogError(
                exception,
                "Unhandled exception while processing {Method} {Path}",
                context.Request.Method,
                context.Request.Path);
        }

        context.Response.Clear();

        var title = ErrorMessages.ForStatus(statusCode);
        var extensions = new Dictionary<string, object?> { [TraceIdKey] = context.TraceIdentifier };

        var result = errors is null
            ? Results.Problem(detail: detail, statusCode: statusCode, title: title, extensions: extensions)
            : Results.ValidationProblem(
                errors.ToDictionary(pair => pair.Key, pair => pair.Value),
                detail: detail,
                statusCode: statusCode,
                title: title,
                extensions: extensions);

        await result.ExecuteAsync(context);
    }
}
