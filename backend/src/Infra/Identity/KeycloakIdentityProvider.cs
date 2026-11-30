using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Application.Exceptions;
using Application.Users.Interfaces;
using Domain.Enums;
using FluentValidation;
using FluentValidation.Results;
using Infra.Persistence.Configurations;
using Microsoft.Extensions.Logging;

namespace Infra.Identity;

// Keeps Keycloak accounts in step with the users, through the Admin REST API and the API's service account.
// Each profile is a realm role with the same name (master, manager, buyer, seller), and the e-mail is the
// username, because the realm uses "e-mail as username".
internal sealed class KeycloakIdentityProvider(
    HttpClient http,
    KeycloakAdminTokenSource tokens,
    KeycloakSettings settings,
    ILogger<KeycloakIdentityProvider> logger) : IIdentityProvider
{
    // camelCase like the Keycloak representations, leaving out nulls (an update never sends credentials).
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public async Task<Guid> CreateAccountAsync(
        IdentityAccount account, string temporaryPassword, CancellationToken cancellationToken)
    {
        var body = Representation(account) with
        {
            Credentials = [new CredentialRepresentation("password", temporaryPassword, Temporary: true)]
        };
        using var response = await SendAsync(HttpMethod.Post, "users", body, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            throw new UserConflictException("email");
        }

        if (response.StatusCode == HttpStatusCode.BadRequest && await MentionsPasswordAsync(response, cancellationToken))
        {
            throw new ValidationException([new ValidationFailure("TemporaryPassword",
                "Temporary password does not meet the password policy.")]);
        }

        EnsureSuccess(response, "create the account");
        var identityId = Guid.Parse(response.Headers.Location!.Segments[^1]);

        try
        {
            await SetProfileAsync(identityId, account.Profile, cancellationToken);
        }
        catch
        {
            // An account without its role would sign in with no permission at all; better not to keep it.
            await DeleteAccountAsync(identityId, CancellationToken.None);
            throw;
        }

        return identityId;
    }

    public async Task UpdateAccountAsync(
        Guid identityId, IdentityAccount account, bool endSessions, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(HttpMethod.Put, $"users/{identityId}", Representation(account),
            cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            // Deleted directly in Keycloak: the user stays in the application, without a login account.
            logger.LogWarning("Login account {IdentityId} no longer exists in Keycloak.", identityId);
            return;
        }

        if (response.StatusCode == HttpStatusCode.Conflict)
        {
            throw new UserConflictException("email");
        }

        EnsureSuccess(response, "update the account");
        await SetProfileAsync(identityId, account.Profile, cancellationToken);

        if (endSessions)
        {
            using var logout = await SendAsync(HttpMethod.Post, $"users/{identityId}/logout", null, cancellationToken);
            EnsureSuccess(logout, "end the account sessions");
        }
    }

    public async Task DeleteAccountAsync(Guid identityId, CancellationToken cancellationToken)
    {
        using var response = await SendAsync(HttpMethod.Delete, $"users/{identityId}", null, cancellationToken);
        if (response.StatusCode != HttpStatusCode.NotFound)
        {
            EnsureSuccess(response, "delete the account");
        }
    }

    // Leaves exactly one profile role on the account; other realm roles (such as default-roles) are kept.
    private async Task SetProfileAsync(Guid identityId, UserProfile profile, CancellationToken cancellationToken)
    {
        var roleName = UserConfiguration.ProfileValues[profile];
        var profileRoles = UserConfiguration.ProfileValues.Values.ToHashSet();

        using var current = await SendAsync(HttpMethod.Get, $"users/{identityId}/role-mappings/realm", null,
            cancellationToken);
        EnsureSuccess(current, "read the account roles");
        var roles = await current.Content.ReadFromJsonAsync<RoleRepresentation[]>(cancellationToken) ?? [];

        var stale = roles.Where(role => profileRoles.Contains(role.Name) && role.Name != roleName).ToArray();
        if (stale.Length > 0)
        {
            using var removed = await SendAsync(HttpMethod.Delete, $"users/{identityId}/role-mappings/realm", stale,
                cancellationToken);
            EnsureSuccess(removed, "remove the previous profile");
        }

        if (roles.All(role => role.Name != roleName))
        {
            using var lookup = await SendAsync(HttpMethod.Get, $"roles/{roleName}", null, cancellationToken);
            EnsureSuccess(lookup, $"find the role {roleName}");
            var role = await lookup.Content.ReadFromJsonAsync<RoleRepresentation>(cancellationToken);

            using var added = await SendAsync(HttpMethod.Post, $"users/{identityId}/role-mappings/realm", new[] { role },
                cancellationToken);
            EnsureSuccess(added, "assign the profile");
        }
    }

    // Network failures, timeouts and Keycloak errors all mean the same to the application: try again later.
    private async Task<HttpResponseMessage> SendAsync(
        HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        try
        {
            var response = await SendOnceAsync(method, path, body, cancellationToken);
            if (response.StatusCode != HttpStatusCode.Unauthorized)
            {
                return response;
            }

            // The cached token may belong to a Keycloak that was restarted: get a new one and retry once.
            response.Dispose();
            tokens.Invalidate();
            return await SendOnceAsync(method, path, body, cancellationToken);
        }
        catch (Exception exception) when (exception is HttpRequestException
                                              || (exception is TaskCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new IdentityProviderUnavailableException("Keycloak did not answer.", exception);
        }
    }

    private async Task<HttpResponseMessage> SendOnceAsync(
        HttpMethod method, string path, object? body, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, $"admin/realms/{settings.Realm}/{path}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await tokens.GetAsync(http, cancellationToken));
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, body.GetType(), options: JsonOptions);
        }

        return await http.SendAsync(request, cancellationToken);
    }

    private void EnsureSuccess(HttpResponseMessage response, string action)
    {
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError("Keycloak answered {StatusCode} when trying to {Action}.", (int)response.StatusCode, action);
            throw new IdentityProviderUnavailableException($"Keycloak could not {action} ({(int)response.StatusCode}).");
        }
    }

    private static async Task<bool> MentionsPasswordAsync(HttpResponseMessage response, CancellationToken cancellationToken)
        => (await response.Content.ReadAsStringAsync(cancellationToken)).Contains("password", StringComparison.OrdinalIgnoreCase);

    private static UserRepresentation Representation(IdentityAccount account)
    {
        var (firstName, lastName) = KeycloakNames.Split(account.FullName);
        return new UserRepresentation(
            Username: account.Email,
            Email: account.Email,
            FirstName: firstName,
            LastName: lastName,
            Enabled: account.Enabled,
            EmailVerified: true);
    }

    private sealed record UserRepresentation(
        string Username,
        string Email,
        string FirstName,
        string LastName,
        bool Enabled,
        bool EmailVerified,
        CredentialRepresentation[]? Credentials = null);

    private sealed record CredentialRepresentation(string Type, string Value, bool Temporary);

    private sealed record RoleRepresentation(string Id, string Name);
}
