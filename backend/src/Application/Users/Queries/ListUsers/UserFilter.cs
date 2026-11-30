using Domain.Enums;

namespace Application.Users.Queries.ListUsers;

// The filter applied to the user list. It comes from the query string or, when aiText is sent, from the AI,
// which may produce nothing else. Every field is optional, and the fields are combined with AND.
public sealed record UserFilter(
    string? Name = null,
    string? Email = null,
    UserStatus? Status = null,
    DateOnly? CreatedFrom = null,
    DateOnly? CreatedTo = null)
{
    public const int MaxNameLength = 100;
    public const int MaxEmailLength = 100;
}
