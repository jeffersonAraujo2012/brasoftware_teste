using MediatR;

namespace Application.Users.Commands.DeleteUser;

public sealed record DeleteUserCommand(long Id) : IRequest;
