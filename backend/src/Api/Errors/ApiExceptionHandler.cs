using Api.Security;
using Application.Exceptions;
using Domain.Exceptions;
using FluentValidation;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;

namespace Api.Errors;

internal sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext context, Exception exception, CancellationToken cancellationToken)
    {
        ProblemDetails problem;
        switch (exception)
        {
            case ValidationException validation:
                problem = ApiProblemDetails.Validation(context, validation.Errors.Select(
                    failure => new KeyValuePair<string, string>(failure.PropertyName, failure.ErrorMessage)));
                break;
            case UserNotFoundException notFound:
                problem = ApiProblemDetails.Create(context, StatusCodes.Status404NotFound, notFound.Message);
                break;
            case DomainException domain:
                problem = ApiProblemDetails.Create(context, StatusCodes.Status400BadRequest, domain.Message);
                break;
            case UserConflictException conflict:
                problem = ApiProblemDetails.Create(context, StatusCodes.Status409Conflict,
                    conflict.Message);
                problem.Extensions["field"] = conflict.Field;
                break;
            case UserSearchNotUnderstoodException notUnderstood:
                problem = ApiProblemDetails.Create(context, StatusCodes.Status422UnprocessableEntity,
                    notUnderstood.Message);
                // Written by the AI in the language of the question; null when the filter itself was rejected.
                problem.Extensions["reason"] = notUnderstood.Reason;
                break;
            case ForbiddenOperationException forbidden:
                problem = ApiProblemDetails.Create(context, StatusCodes.Status403Forbidden, forbidden.Message);
                break;
            case IdentityProviderUnavailableException identityUnavailable:
                // The cause (Keycloak down, misconfigured service account) goes to the log, not to the client.
                logger.LogWarning(identityUnavailable, "Identity provider is unavailable: {Reason}", identityUnavailable.Message);
                problem = ApiProblemDetails.Create(context, StatusCodes.Status503ServiceUnavailable,
                    "The login service is unavailable, so no change was saved. Try again later.");
                break;
            case UserSearchInterpreterUnavailableException unavailable:
                // The cause (no key, provider error, timeout) goes to the log, not to the client.
                logger.LogWarning(unavailable, "AI search is unavailable: {Reason}", unavailable.Message);
                problem = ApiProblemDetails.Create(context, StatusCodes.Status503ServiceUnavailable,
                    "The AI search is unavailable. Try again later or use the filters.");
                break;
            default:
                logger.LogError("Unhandled API error {ExceptionType} for trace {TraceId}.",
                    exception.GetType().Name, ApiProblemDetails.TraceId(context));
                problem = ApiProblemDetails.Create(context, StatusCodes.Status500InternalServerError,
                    "An unexpected error occurred.");
                break;
        }

        await ApiProblemDetails.WriteAsync(context, problem, cancellationToken);
        return true;
    }
}
