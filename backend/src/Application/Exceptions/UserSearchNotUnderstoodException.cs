namespace Application.Exceptions;

public sealed class UserSearchNotUnderstoodException(string? reason)
    : Exception("The search text could not be turned into a user filter.")
{
    // Written by the AI for the person who searched. It is shown as is, never used to make decisions.
    public string? Reason { get; } = reason;
}
