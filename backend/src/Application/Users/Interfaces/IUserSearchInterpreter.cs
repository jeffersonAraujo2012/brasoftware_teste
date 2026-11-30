using Application.Users.Queries.ListUsers;

namespace Application.Users.Interfaces;

// Turns a question in natural language into a user filter. The implementation receives only the question
// and today's date: no user data leaves the application.
public interface IUserSearchInterpreter
{
    // Throws UserSearchInterpreterUnavailableException when it cannot answer: not configured,
    // timeout, provider error, or a response outside the expected format.
    Task<UserSearchInterpretation> InterpretAsync(string text, DateOnly today, CancellationToken cancellationToken);
}
