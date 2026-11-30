using System.ComponentModel;
using Application.Users.Queries.ListUsers;
using Microsoft.AspNetCore.Mvc;

namespace Api.Requests;

public sealed class ListUsersRequest
{
    [FromQuery(Name = "page")]
    [Description("Page number starting at 1. Defaults to 1.")]
    public int Page { get; init; } = ListUsersQuery.DefaultPage;

    [FromQuery(Name = "pageSize")]
    [Description("Number of users per page, from 1 to 100. Defaults to 20.")]
    public int PageSize { get; init; } = ListUsersQuery.DefaultPageSize;

    [FromQuery(Name = "sortBy")]
    [Description("Sort field: fullName, email, cpf, createdAt, or status. Defaults to createdAt.")]
    public string? SortBy { get; init; } = ListUsersQuery.DefaultSortBy;

    [FromQuery(Name = "sortDirection")]
    [Description("Primary sort direction: asc or desc. Defaults to desc. ID breaks ties in ascending order.")]
    public string? SortDirection { get; init; } = ListUsersQuery.DefaultSortDirection;

    [FromQuery(Name = "aiText")]
    [Description("Question in natural language, such as \"inactive users created in October\", up to 200 characters. "
        + "The AI turns it into a filter that replaces name, email, status, createdFrom, and createdTo.")]
    public string? AiText { get; init; }

    [FromQuery(Name = "name")]
    [Description("Part of the full name, ignoring case. Up to 100 characters.")]
    public string? Name { get; init; }

    [FromQuery(Name = "email")]
    [Description("Part of the e-mail, ignoring case, such as a domain. Up to 100 characters.")]
    public string? Email { get; init; }

    [FromQuery(Name = "status")]
    [Description("active or inactive.")]
    public string? Status { get; init; }

    [FromQuery(Name = "createdFrom")]
    [Description("First creation day, as yyyy-MM-dd, in the business time zone (America/Sao_Paulo by default).")]
    public DateOnly? CreatedFrom { get; init; }

    [FromQuery(Name = "createdTo")]
    [Description("Last creation day, included, as yyyy-MM-dd, in the business time zone (America/Sao_Paulo by default).")]
    public DateOnly? CreatedTo { get; init; }
}
