using Application.Exceptions;
using Application.Users.Interfaces;

namespace Api.IntegrationTests.Fixtures;

// In-memory stand-in for Keycloak: keeps the accounts, rejects a repeated e-mail like the real realm does,
// and lets tests make it unavailable. Thread-safe, because some tests send requests at the same time.
internal sealed class FakeIdentityProvider : IIdentityProvider
{
    private readonly Lock _lock = new();
    private readonly Dictionary<Guid, FakeAccount> _accounts = [];

    public bool Unavailable { get; set; }

    public IReadOnlyDictionary<Guid, FakeAccount> Accounts
    {
        get
        {
            lock (_lock)
            {
                return new Dictionary<Guid, FakeAccount>(_accounts);
            }
        }
    }

    public Task<Guid> CreateAccountAsync(IdentityAccount account, string temporaryPassword, CancellationToken cancellationToken)
    {
        ThrowIfUnavailable();
        lock (_lock)
        {
            ThrowIfEmailTaken(account.Email, except: null);
            var id = Guid.NewGuid();
            _accounts[id] = new FakeAccount(account, temporaryPassword, SessionsEnded: 0);
            return Task.FromResult(id);
        }
    }

    public Task UpdateAccountAsync(Guid identityId, IdentityAccount account, bool endSessions, CancellationToken cancellationToken)
    {
        ThrowIfUnavailable();
        lock (_lock)
        {
            if (!_accounts.TryGetValue(identityId, out var current))
            {
                return Task.CompletedTask;
            }

            ThrowIfEmailTaken(account.Email, except: identityId);
            _accounts[identityId] = current with
            {
                Account = account,
                SessionsEnded = current.SessionsEnded + (endSessions ? 1 : 0)
            };
            return Task.CompletedTask;
        }
    }

    public Task DeleteAccountAsync(Guid identityId, CancellationToken cancellationToken)
    {
        ThrowIfUnavailable();
        lock (_lock)
        {
            _accounts.Remove(identityId);
            return Task.CompletedTask;
        }
    }

    private void ThrowIfUnavailable()
    {
        if (Unavailable)
        {
            throw new IdentityProviderUnavailableException("Fake Keycloak is down.");
        }
    }

    private void ThrowIfEmailTaken(string email, Guid? except)
    {
        if (_accounts.Any(pair => pair.Key != except
                                  && string.Equals(pair.Value.Account.Email, email, StringComparison.OrdinalIgnoreCase)))
        {
            throw new UserConflictException("email");
        }
    }
}

internal sealed record FakeAccount(IdentityAccount Account, string? TemporaryPassword, int SessionsEnded);
