using Application.Exceptions;
using Application.Users.Interfaces;
using MediatR;

namespace Application.Users.Commands.DeleteUser;

// The login account goes first, so a deleted user can never sign in again; if the identity provider is down,
// nothing is deleted.
internal sealed class DeleteUserCommandHandler(IUserRepository repository, IIdentityProvider identityProvider)
    : IRequestHandler<DeleteUserCommand>
{
    public async Task Handle(DeleteUserCommand request, CancellationToken cancellationToken)
    {
        var user = await repository.GetByIdAsync(request.Id, cancellationToken)
            ?? throw new UserNotFoundException(request.Id);

        if (user.IdentityId is { } identityId)
        {
            await identityProvider.DeleteAccountAsync(identityId, cancellationToken);
        }

        await repository.DeleteAsync(user, cancellationToken);
    }
}
