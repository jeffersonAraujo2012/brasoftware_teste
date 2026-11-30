using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Application.Exceptions;

namespace Infra.Identity;

// Token of the API's service account (client credentials), cached until shortly before it expires,
// so admin calls do not ask Keycloak for a new token every time.
internal sealed class KeycloakAdminTokenSource(KeycloakSettings settings, TimeProvider timeProvider)
{
    private static readonly TimeSpan RenewBeforeExpiry = TimeSpan.FromSeconds(30);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private string? _token;
    private DateTimeOffset _expiresAt;

    public async Task<string> GetAsync(HttpClient http, CancellationToken cancellationToken)
    {
        if (_token is not null && timeProvider.GetUtcNow() < _expiresAt)
        {
            return _token;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            if (_token is not null && timeProvider.GetUtcNow() < _expiresAt)
            {
                return _token;
            }

            using var response = await http.PostAsync($"realms/{settings.Realm}/protocol/openid-connect/token",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "client_credentials",
                    ["client_id"] = settings.AdminClientId,
                    ["client_secret"] = settings.AdminClientSecret!
                }), cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                throw new IdentityProviderUnavailableException(
                    $"Keycloak refused the API service account ({(int)response.StatusCode}).");
            }

            var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken)
                ?? throw new IdentityProviderUnavailableException("Keycloak returned an empty token response.");
            _token = token.AccessToken;
            _expiresAt = timeProvider.GetUtcNow().AddSeconds(token.ExpiresIn) - RenewBeforeExpiry;
            return _token;
        }
        finally
        {
            _gate.Release();
        }
    }

    // Forgets the token, for example after Keycloak answered 401 because it was restarted.
    public void Invalidate() => _token = null;

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("expires_in")] int ExpiresIn);
}
