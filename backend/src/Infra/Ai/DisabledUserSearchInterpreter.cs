using Application.Exceptions;
using Application.Users.Interfaces;
using Application.Users.Queries.ListUsers;

namespace Infra.Ai;

// Used while no OpenAI key is configured: the search still works, matching the text against names and e-mails.
internal sealed class DisabledUserSearchInterpreter : IUserSearchInterpreter
{
    public Task<UserSearchInterpretation> InterpretAsync(
        string text, DateOnly today, CancellationToken cancellationToken)
        => throw new UserSearchInterpreterUnavailableException("No OpenAI API key is configured.");
}
