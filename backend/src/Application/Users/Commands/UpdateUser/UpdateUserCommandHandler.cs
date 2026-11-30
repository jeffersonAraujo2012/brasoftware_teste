using Application.Exceptions;
using Application.Users.DTOs;
using Application.Users.Interfaces;
using Domain.Enums;
using Domain.ValueObjects;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Users.Commands.UpdateUser;

// The login account is updated first: if the identity provider is down, nothing changes. If the database
// then refuses the change (for example, a CPF already in use), the account gets its previous data back.
internal sealed class UpdateUserCommandHandler(
    IUserRepository repository,
    IIdentityProvider identityProvider,
    ILogger<UpdateUserCommandHandler> logger)
    : IRequestHandler<UpdateUserCommand, UserDto>
{
    public async Task<UserDto> Handle(UpdateUserCommand request, CancellationToken cancellationToken)
    {
        var user = await repository.GetByIdAsync(request.Id, cancellationToken)
            ?? throw new UserNotFoundException(request.Id);
        var previous = IdentityAccount.From(user);

        user.Update(
            request.FullName!,
            Email.Create(request.Email),
            Cpf.Create(request.Cpf),
            request.Status!.Value,
            request.Profile!.Value);

        // Users created before login existed (such as seeded users) have no account to update.
        if (user.IdentityId is not { } identityId)
        {
            await repository.UpdateAsync(user, cancellationToken);
            return UserDto.FromEntity(user);
        }

        // A deactivated user or a new profile must not keep using the old token for long.
        var endSessions = user.Status == UserStatus.Inactive || user.Profile != previous.Profile;
        await identityProvider.UpdateAccountAsync(identityId, IdentityAccount.From(user), endSessions, cancellationToken);

        try
        {
            await repository.UpdateAsync(user, cancellationToken);
        }
        catch
        {
            await RestoreAccountAsync(identityId, previous);
            throw;
        }

        return UserDto.FromEntity(user);
    }

    private async Task RestoreAccountAsync(Guid identityId, IdentityAccount previous)
    {
        try
        {
            await identityProvider.UpdateAccountAsync(identityId, previous, endSessions: false, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Login account {IdentityId} was updated but its user was not, " +
                "and the account could not be restored. Check it in Keycloak.", identityId);
        }
    }
}
