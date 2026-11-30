using Application.Users.DTOs;
using Application.Users.Queries.ListUsers;
using Domain.Enums;

namespace Api.Responses;

// Filter is the filter that was applied, so the interface can show what the AI understood.
public sealed record ListUsersResponse(
    UserFilterResponse Filter,
    IReadOnlyList<UserResponse> Items, int Page, int PageSize, int TotalItems, int TotalPages)
{
    internal static ListUsersResponse From(UserListDto list)
        => new(UserFilterResponse.From(list.Filter),
            list.Page.Items.Select(UserResponse.From).ToArray(), list.Page.Page,
            list.Page.PageSize, list.Page.TotalItems, list.Page.TotalPages);
}

public sealed record UserFilterResponse(
    string? Name, string? Email, UserStatus? Status, DateOnly? CreatedFrom, DateOnly? CreatedTo)
{
    internal static UserFilterResponse From(UserFilter filter)
        => new(filter.Name, filter.Email, filter.Status, filter.CreatedFrom, filter.CreatedTo);
}
