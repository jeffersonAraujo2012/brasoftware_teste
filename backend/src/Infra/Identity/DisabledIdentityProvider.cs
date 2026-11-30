using Application.Exceptions;
using Application.Users.Interfaces;

namespace Infra.Identity;

// Used when no Keycloak service account is configured: reading users works, changing them answers 503.
internal sealed class DisabledIdentityProvider : IIdentityProvider
{
    private const string Reason = "No Keycloak service account is configured (Keycloak:AdminClientSecret).";

    public Task<Guid> CreateAccountAsync(IdentityAccount account, string temporaryPassword, CancellationToken cancellationToken)
        => throw new IdentityProviderUnavailableException(Reason);

    public Task UpdateAccountAsync(Guid identityId, IdentityAccount account, bool endSessions, CancellationToken cancellationToken)
        => throw new IdentityProviderUnavailableException(Reason);

    public Task DeleteAccountAsync(Guid identityId, CancellationToken cancellationToken)
        => throw new IdentityProviderUnavailableException(Reason);
}
