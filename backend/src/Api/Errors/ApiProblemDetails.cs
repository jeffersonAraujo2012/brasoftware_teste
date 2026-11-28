using System.Diagnostics;
using System.Text.Json;
using Api.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Api.Errors;

internal static class ApiProblemDetails
{
    internal const string MediaType = "application/problem+json";

    private const string BodyKey = "body";
    private const string InvalidValueMessage = "The value is invalid.";
    private const string InvalidJsonMessage = "The request body is not valid JSON.";

    internal static string TraceId(HttpContext context)
        => Activity.Current?.Id ?? context.TraceIdentifier;

    internal static IActionResult FromModelState(ActionContext context)
    {
        var failures = context.ModelState
            .Where(entry => entry.Value is { Errors.Count: > 0 })
            .SelectMany(entry => entry.Value!.Errors.Select(error => (entry.Key, Error: error)))
            .ToArray();

        // Malformed JSON is a problem with the whole body, even when the reader stopped inside a property.
        if (failures.Any(failure => IsJsonSyntaxError(failure.Error)))
        {
            return new ProblemResult(Validation(context.HttpContext, [new(BodyKey, InvalidJsonMessage)]));
        }

        // A field error already explains why the body could not be bound, so the body entry would only repeat it.
        var hasFieldErrors = failures.Any(failure => !IsBodyKey(failure.Key));
        var errors = failures
            .Where(failure => !hasFieldErrors || !IsBodyKey(failure.Key))
            .Select(failure => new KeyValuePair<string, string>(failure.Key, ClientMessage(failure.Error)));
        return new ProblemResult(Validation(context.HttpContext, errors));
    }

    internal static ValidationProblemDetails Validation(
        HttpContext context, IEnumerable<KeyValuePair<string, string>> failures)
    {
        var errors = failures.GroupBy(failure => NormalizeKey(failure.Key))
            .ToDictionary(group => group.Key, group => group.Select(failure => failure.Value).Distinct().ToArray());
        return new ValidationProblemDetails(errors)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "One or more validation errors occurred.",
            Extensions = { ["traceId"] = TraceId(context) }
        };
    }

    internal static ProblemDetails Create(HttpContext context, int status, string title)
        => new()
        {
            Status = status,
            Title = title,
            Extensions = { ["traceId"] = TraceId(context) }
        };

    internal static Task WriteAsync(HttpContext context, ProblemDetails problem, CancellationToken cancellationToken)
    {
        context.Response.StatusCode = problem.Status!.Value;
        return context.Response.WriteAsJsonAsync(problem, problem.GetType(), options: null,
            contentType: MediaType, cancellationToken: cancellationToken);
    }

    // System.Text.Json reports a syntax error by wrapping its reader's JsonException in another JsonException.
    // Conversion failures carry a different inner exception, or none when a converter throws.
    private static bool IsJsonSyntaxError(ModelError error)
        => error.Exception is JsonException { InnerException: JsonException };

    private static string ClientMessage(ModelError error)
        => error.Exception is InvalidContractValueException contractError ? contractError.Message : InvalidValueMessage;

    private static bool IsBodyKey(string key)
        => key is "" or "$" || string.Equals(key, "request", StringComparison.OrdinalIgnoreCase);

    private static string NormalizeKey(string key)
        => IsBodyKey(key) ? BodyKey : JsonNamingPolicy.CamelCase.ConvertName(key[(key.LastIndexOf('.') + 1)..]);

    // Writes binding errors the same way ApiExceptionHandler writes every other problem, so all responses share
    // one serializer and the same Content-Type.
    private sealed class ProblemResult(ProblemDetails problem) : IActionResult
    {
        public Task ExecuteResultAsync(ActionContext context)
            => WriteAsync(context.HttpContext, problem, context.HttpContext.RequestAborted);
    }
}
