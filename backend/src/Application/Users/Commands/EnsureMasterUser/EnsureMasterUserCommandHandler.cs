using Application.Users.Commands.CreateUser;
using Application.Users.Interfaces;
using Domain.Enums;
using MediatR;

namespace Application.Users.Commands.EnsureMasterUser;

// Reuses CreateUserCommand, so the master goes through the same validation and gets its login account
// the same way as any other user.
internal sealed class EnsureMasterUserCommandHandler(IUserRepository repository, ISender sender)
    : IRequestHandler<EnsureMasterUserCommand, bool>
{
    public async Task<bool> Handle(EnsureMasterUserCommand request, CancellationToken cancellationToken)
    {
        if (await repository.AnyWithProfileAsync(UserProfile.Master, cancellationToken))
        {
            return false;
        }

        var command = new CreateUserCommand(
            request.FullName,
            request.Email,
            request.Cpf,
            UserStatus.Active,
            UserProfile.Master,
            request.TemporaryPassword);
        await sender.Send(command, cancellationToken);
        return true;
    }
}
