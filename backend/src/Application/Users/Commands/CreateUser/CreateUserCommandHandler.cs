using Application.Users.DTOs;
using Application.Users.Interfaces;
using Domain.Entities;
using Domain.ValueObjects;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Application.Users.Commands.CreateUser;

// The login account is created first: if the identity provider is down, nothing is saved. If the database
// then refuses the user (for example, a CPF already in use), the account is deleted again.
internal sealed class CreateUserCommandHandler(
    IUserRepository repository,
    IIdentityProvider identityProvider,
    TimeProvider timeProvider,
    ILogger<CreateUserCommandHandler> logger)
    : IRequestHandler<CreateUserCommand, UserDto>
{
    public async Task<UserDto> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow().UtcDateTime;
        // Match the precision persisted by PostgreSQL so reads preserve the creation response.
        var createdAt = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
        var user = User.Create(
            request.FullName!,
            Email.Create(request.Email),
            Cpf.Create(request.Cpf),
            createdAt,
            request.Status!.Value,
            request.Profile!.Value);

        var identityId = await identityProvider.CreateAccountAsync(
            IdentityAccount.From(user),
            request.TemporaryPassword!,
            cancellationToken);
        user.LinkIdentity(identityId);

        try
        {
            await repository.AddAsync(user, cancellationToken);
        }
        catch
        {
            await DeleteOrphanAccountAsync(identityId);
            throw;
        }

        return UserDto.FromEntity(user);
    }

    private async Task DeleteOrphanAccountAsync(Guid identityId)
    {
        try
        {
            // Not cancellable: the request may have been cancelled, but the account must not be left behind.
            await identityProvider.DeleteAccountAsync(identityId, CancellationToken.None);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Login account {IdentityId} was created but its user was not saved, " +
                "and the account could not be deleted. Delete it in Keycloak.", identityId);
        }
    }
}
