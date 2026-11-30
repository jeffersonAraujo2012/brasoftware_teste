using Domain.Entities;
using Domain.Enums;

namespace Application.Users.Interfaces;

// Keeps the login accounts in step with the users of the application. The implementation talks to the
// identity provider (Keycloak); the application only knows accounts, profiles and whether they may sign in.
public interface IIdentityProvider
{
    // Creates an enabled or disabled account with a temporary password, which must be changed on first login.
    // Returns the account id. Throws UserConflictException when the e-mail already has an account.
    Task<Guid> CreateAccountAsync(IdentityAccount account, string temporaryPassword, CancellationToken cancellationToken);

    // Replaces the account data and profile. With endSessions, open sessions are closed, so a refresh token
    // stops working and the change takes effect within the access token lifetime.
    Task UpdateAccountAsync(Guid identityId, IdentityAccount account, bool endSessions, CancellationToken cancellationToken);

    // Deleting an account that no longer exists is not an error.
    Task DeleteAccountAsync(Guid identityId, CancellationToken cancellationToken);
}

// Every method throws IdentityProviderUnavailableException when the provider cannot be reached.
public sealed record IdentityAccount(string FullName, string Email, UserProfile Profile, bool Enabled)
{
    public static IdentityAccount From(User user)
        => new(user.FullName, user.Email.Value, user.Profile, user.Status == UserStatus.Active);
}
