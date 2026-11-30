using Application.Exceptions;
using Application.Time;
using Application.Users.DTOs;
using Application.Users.Interfaces;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Users.Queries.ListUsers;

internal sealed class ListUsersQueryHandler(
    IUserSearchInterpreter interpreter,
    IValidator<ListUsersQuery> validator,
    IUserReadService readService,
    TimeProvider timeProvider,
    BusinessTimeZone timeZone,
    ILogger<ListUsersQueryHandler> logger)
    : IRequestHandler<ListUsersQuery, UserListDto>
{
    public async Task<UserListDto> Handle(ListUsersQuery request, CancellationToken cancellationToken)
    {
        // aiText wins: the filter understood by the AI replaces the filters sent in the query string.
        var filter = string.IsNullOrWhiteSpace(request.AiText)
            ? ToFilter(request)
            : await InterpretAsync(request, cancellationToken);

        var (items, totalItems) = await readService.ListAsync(filter, request.Page, request.PageSize,
            ListUsersQuery.SortFields[request.SortBy!], ListUsersQuery.SortDirections[request.SortDirection!],
            cancellationToken);
        var totalPages = totalItems == 0 ? 0 : 1 + (totalItems - 1) / request.PageSize;

        return new UserListDto(filter, new UserPageDto(items, request.Page, request.PageSize, totalItems, totalPages));
    }

    private static UserFilter ToFilter(ListUsersQuery request)
        => new(
            Normalize(request.Name),
            Normalize(request.Email),
            request.Status is null ? null : ListUsersQuery.Statuses[request.Status],
            request.CreatedFrom,
            request.CreatedTo);

    private static string? Normalize(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    // Throws UserSearchInterpreterUnavailableException when the AI cannot answer, which the API reports as 503.
    private async Task<UserFilter> InterpretAsync(ListUsersQuery request, CancellationToken cancellationToken)
    {
        // The AI works out "this month" or "yesterday" from the day people are living in, not the UTC day.
        var today = timeZone.Today(timeProvider);
        var interpretation = await interpreter.InterpretAsync(request.AiText!.Trim(), today, cancellationToken);

        if (interpretation.Filter is not { } filter)
        {
            throw new UserSearchNotUnderstoodException(interpretation.UnsupportedReason);
        }

        // The AI filter goes through the same rules as filters typed in the query string.
        var understood = request with
        {
            AiText = null,
            Name = filter.Name,
            Email = filter.Email,
            Status = filter.Status is { } status ? ListUsersQuery.StatusValue(status) : null,
            CreatedFrom = filter.CreatedFrom,
            CreatedTo = filter.CreatedTo
        };
        var validation = await validator.ValidateAsync(understood, cancellationToken);
        if (!validation.IsValid)
        {
            // The AI understood something that makes no sense, such as an end date before the start date.
            // Asking the person to rephrase is safer than guessing which part is wrong.
            logger.LogWarning("User search rejected the filter returned by the AI: {Errors}",
                string.Join("; ", validation.Errors.Select(error => error.ErrorMessage)));
            throw new UserSearchNotUnderstoodException(null);
        }

        return ToFilter(understood);
    }
}
