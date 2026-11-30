using MediatR;

namespace Application.Users.Commands.EnsureMasterUser;

// Creates the first master user when there is none, so a new installation has someone who can sign in.
// Returns true when the user was created now, and false when a master already existed.
public sealed record EnsureMasterUserCommand(string? FullName, string? Email, string? Cpf, string? TemporaryPassword)
    : IRequest<bool>;
