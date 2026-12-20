using System.Text.Json;
using FitTrack.Api.Constants;
using Microsoft.AspNetCore.Mvc;

namespace FitTrack.Api.Middleware;

// Builds the 400 response for invalid input: field name -> messages, without internal type names.
public static class ValidationResponses
{
    // System.Text.Json reports a value it cannot read under a path that starts with this prefix.
    private const string JsonPathPrefix = "$";

    public static IActionResult Create(ActionContext context)
    {
        var invalid = context.ModelState.Where(entry => entry.Value is { Errors.Count: > 0 }).ToList();
        var unreadable = invalid.Where(entry => entry.Key.StartsWith(JsonPathPrefix, StringComparison.Ordinal)).ToList();

        var errors = unreadable.Count > 0
            ? unreadable.ToDictionary(
                entry => FieldName(entry.Key[JsonPathPrefix.Length..].TrimStart('.')),
                _ => new[] { ValidationMessages.InvalidValue })
            : invalid.ToDictionary(
                entry => FieldName(entry.Key),
                entry => entry.Value!.Errors
                    .Select(error => entry.Key.Length == 0 ? ValidationMessages.InvalidRequestBody : error.ErrorMessage)
                    // Two attributes of one field can share a message.
                    .Distinct()
                    .ToArray());

        var problem = new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = ErrorMessages.BadRequest,
        };
        problem.Extensions[ExceptionHandlingMiddleware.TraceIdKey] = context.HttpContext.TraceIdentifier;

        return new BadRequestObjectResult(problem);
    }

    // Every segment of a nested path becomes camelCase: "Workouts[0].Exercises[1].ExerciseId" -> "workouts[0].exercises[1].exerciseId".
    private static string FieldName(string key) =>
        key.Length == 0
            ? "body"
            : string.Join('.', key.Split('.').Select(segment => JsonNamingPolicy.CamelCase.ConvertName(segment)));
}
