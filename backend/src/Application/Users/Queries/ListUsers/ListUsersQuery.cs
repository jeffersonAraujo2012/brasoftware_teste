using Application.Users.DTOs;
using Domain.Enums;
using MediatR;

namespace Application.Users.Queries.ListUsers;

// Lists users by page. The filter comes from Name, Email, Status, CreatedFrom and CreatedTo, unless AiText
// is sent: then the AI turns the question into a filter that replaces them.
public sealed record ListUsersQuery(
    int Page = ListUsersQuery.DefaultPage,
    int PageSize = ListUsersQuery.DefaultPageSize,
    string? SortBy = ListUsersQuery.DefaultSortBy,
    string? SortDirection = ListUsersQuery.DefaultSortDirection,
    string? AiText = null,
    string? Name = null,
    string? Email = null,
    string? Status = null,
    DateOnly? CreatedFrom = null,
    DateOnly? CreatedTo = null) : IRequest<UserListDto>
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;
    public const string DefaultSortBy = "createdAt";
    public const string DefaultSortDirection = "desc";

    // Long enough for a question; short enough to keep the AI request small and cheap.
    public const int MaxAiTextLength = 200;

    internal static readonly IReadOnlyDictionary<string, UserSortField> SortFields =
        new Dictionary<string, UserSortField>(StringComparer.Ordinal)
        {
            ["fullName"] = UserSortField.FullName,
            ["email"] = UserSortField.Email,
            ["cpf"] = UserSortField.Cpf,
            ["createdAt"] = UserSortField.CreatedAt,
            ["status"] = UserSortField.Status
        };

    internal static readonly IReadOnlyDictionary<string, SortDirection> SortDirections =
        new Dictionary<string, SortDirection>(StringComparer.Ordinal)
        {
            ["asc"] = ListUsers.SortDirection.Asc,
            ["desc"] = ListUsers.SortDirection.Desc
        };

    // The same values as the JSON contract, with the same exact casing.
    internal static readonly IReadOnlyDictionary<string, UserStatus> Statuses =
        new Dictionary<string, UserStatus>(StringComparer.Ordinal)
        {
            ["active"] = UserStatus.Active,
            ["inactive"] = UserStatus.Inactive
        };

    internal static string StatusValue(UserStatus status) => Statuses.Single(pair => pair.Value == status).Key;
}
