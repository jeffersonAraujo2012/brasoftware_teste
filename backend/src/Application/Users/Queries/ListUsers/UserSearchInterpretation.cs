namespace Application.Users.Queries.ListUsers;

// What the interpreter understood: either a filter or the reason why the request is not a user search.
public sealed record UserSearchInterpretation
{
    private UserSearchInterpretation(UserFilter? filter, string? unsupportedReason)
    {
        Filter = filter;
        UnsupportedReason = unsupportedReason;
    }

    public UserFilter? Filter { get; }

    public string? UnsupportedReason { get; }

    public static UserSearchInterpretation Understood(UserFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        return new UserSearchInterpretation(filter, null);
    }

    public static UserSearchInterpretation Unsupported(string? reason) => new(null, reason);
}
