using System.Net;
using System.Text;
using System.Text.Json;
using Application.Exceptions;
using Application.Users.Interfaces;
using Domain.Enums;
using FluentValidation;
using Infra.Identity;
using Microsoft.Extensions.Logging.Abstractions;

namespace Api.IntegrationTests;

// Runs the real Keycloak adapter against a fake HTTP server: checks each Admin API call it makes and how it
// handles every kind of answer. No request reaches Keycloak.
public sealed class KeycloakIdentityProviderTests
{
    private static readonly Guid AccountId = Guid.Parse("6f1d2a8e-3c4b-4d5e-9f60-7a8b9c0d1e2f");
    private static readonly IdentityAccount Seller = new("Sample Person", "person@example.test", UserProfile.Seller, Enabled: true);

    private const string AdminPath = "/admin/realms/user-management";
    private const string RoleSeller = """{"id":"r-seller","name":"seller"}""";
    private const string RoleBuyer = """{"id":"r-buyer","name":"buyer"}""";

    // REVIEW: Service account token: client credentials, cached between calls, renewed once after a 401.

    [Fact]
    public async Task AsksForAServiceAccountTokenWithClientCredentials()
    {
        var server = new FakeKeycloak();

        await Provider(server).DeleteAccountAsync(AccountId, CancellationToken.None);

        var token = server.Requests[0];
        Assert.Equal("POST /realms/user-management/protocol/openid-connect/token", token.Line);
        Assert.Equal("grant_type=client_credentials&client_id=user-management-api&client_secret=api-secret", token.Body);
        Assert.Equal("Bearer admin-token-1", server.Requests[1].Authorization);
    }

    [Fact]
    public async Task ReusesTheTokenBetweenCalls()
    {
        var server = new FakeKeycloak();
        var provider = Provider(server);

        await provider.DeleteAccountAsync(AccountId, CancellationToken.None);
        await provider.DeleteAccountAsync(AccountId, CancellationToken.None);

        Assert.Single(server.Requests, request => request.Line.EndsWith("/token"));
    }

    [Fact]
    public async Task RenewsTheTokenOnceWhenKeycloakRejectsIt()
    {
        var server = new FakeKeycloak();
        server.On($"DELETE {AdminPath}/users/{AccountId}", HttpStatusCode.Unauthorized);
        server.On($"DELETE {AdminPath}/users/{AccountId}", HttpStatusCode.NoContent);

        await Provider(server).DeleteAccountAsync(AccountId, CancellationToken.None);

        Assert.Equal(2, server.Requests.Count(request => request.Line.EndsWith("/token")));
        Assert.Equal("Bearer admin-token-2", server.Requests[^1].Authorization);
    }

    // REVIEW: CreateAccountAsync: POST users with a temporary password, then the profile role.

    [Fact]
    public async Task CreateSendsTheAccountWithATemporaryPassword()
    {
        var server = WithNewAccount(new FakeKeycloak(), roles: "[]");

        var id = await Provider(server).CreateAccountAsync(Seller, "Temp#2026", CancellationToken.None);

        Assert.Equal(AccountId, id);
        using var body = JsonDocument.Parse(server.Find($"POST {AdminPath}/users").Body!);
        var root = body.RootElement;
        Assert.Equal("person@example.test", root.GetProperty("username").GetString());
        Assert.Equal("person@example.test", root.GetProperty("email").GetString());
        Assert.Equal("Sample", root.GetProperty("firstName").GetString());
        Assert.Equal("Person", root.GetProperty("lastName").GetString());
        Assert.True(root.GetProperty("enabled").GetBoolean());
        Assert.True(root.GetProperty("emailVerified").GetBoolean());
        var credential = Assert.Single(root.GetProperty("credentials").EnumerateArray());
        Assert.Equal("password", credential.GetProperty("type").GetString());
        Assert.Equal("Temp#2026", credential.GetProperty("value").GetString());
        Assert.True(credential.GetProperty("temporary").GetBoolean());
    }

    [Fact]
    public async Task CreateAssignsTheProfileRole()
    {
        var server = WithNewAccount(new FakeKeycloak(), roles: "[]");

        await Provider(server).CreateAccountAsync(Seller, "Temp#2026", CancellationToken.None);

        Assert.Equal($"[{RoleSeller}]", server.Find($"POST {AdminPath}/users/{AccountId}/role-mappings/realm").Body);
    }

    [Fact]
    public async Task CreateUsesTheSingleNameForBothNames()
    {
        var server = WithNewAccount(new FakeKeycloak(), roles: "[]");

        await Provider(server).CreateAccountAsync(Seller with { FullName = "Madonna" }, "Temp#2026", CancellationToken.None);

        using var body = JsonDocument.Parse(server.Find($"POST {AdminPath}/users").Body!);
        Assert.Equal("Madonna", body.RootElement.GetProperty("firstName").GetString());
        Assert.Equal("Madonna", body.RootElement.GetProperty("lastName").GetString());
    }

    [Fact]
    public async Task CreateOfAnExistingEmailMeansEmailConflict()
    {
        var server = new FakeKeycloak();
        server.On($"POST {AdminPath}/users", HttpStatusCode.Conflict, """{"errorMessage":"User exists with same email"}""");

        var error = await Assert.ThrowsAsync<UserConflictException>(
            () => Provider(server).CreateAccountAsync(Seller, "Temp#2026", CancellationToken.None));

        Assert.Equal("email", error.Field);
    }

    [Fact]
    public async Task PasswordRefusedByThePolicyMeansValidationError()
    {
        var server = new FakeKeycloak();
        server.On($"POST {AdminPath}/users", HttpStatusCode.BadRequest,
            """{"error":"invalidPasswordNotUsernameMessage","error_description":"Invalid password: must not be equal to the username."}""");

        var error = await Assert.ThrowsAsync<ValidationException>(
            () => Provider(server).CreateAccountAsync(Seller, "person@example.test", CancellationToken.None));

        var failure = Assert.Single(error.Errors);
        Assert.Equal("TemporaryPassword", failure.PropertyName);
    }

    [Fact]
    public async Task AccountWithoutItsRoleIsDeletedAgain()
    {
        var server = WithNewAccount(new FakeKeycloak(), roles: "[]");
        server.On($"POST {AdminPath}/users/{AccountId}/role-mappings/realm", HttpStatusCode.InternalServerError);

        await Assert.ThrowsAsync<IdentityProviderUnavailableException>(
            () => Provider(server).CreateAccountAsync(Seller, "Temp#2026", CancellationToken.None));

        Assert.Contains(server.Requests, request => request.Line == $"DELETE {AdminPath}/users/{AccountId}");
    }

    // REVIEW: UpdateAccountAsync: PUT users/{id}, replace the profile role, end the sessions when asked.

    [Fact]
    public async Task UpdateSendsTheAccountWithoutCredentials()
    {
        var server = new FakeKeycloak();
        server.On($"GET {AdminPath}/users/{AccountId}/role-mappings/realm", HttpStatusCode.OK, $"[{RoleSeller}]");

        await Provider(server).UpdateAccountAsync(AccountId, Seller with { Enabled = false }, endSessions: false,
            CancellationToken.None);

        using var body = JsonDocument.Parse(server.Find($"PUT {AdminPath}/users/{AccountId}").Body!);
        Assert.False(body.RootElement.GetProperty("enabled").GetBoolean());
        Assert.False(body.RootElement.TryGetProperty("credentials", out _));
        Assert.DoesNotContain(server.Requests, request => request.Line.EndsWith("/logout"));
    }

    [Fact]
    public async Task UpdateReplacesTheStaleProfileRoleAndKeepsOtherRoles()
    {
        var server = new FakeKeycloak();
        server.On($"GET {AdminPath}/users/{AccountId}/role-mappings/realm", HttpStatusCode.OK,
            $$"""[{{RoleSeller}},{"id":"r-default","name":"default-roles-user-management"}]""");
        server.On($"GET {AdminPath}/roles/buyer", HttpStatusCode.OK, RoleBuyer);

        await Provider(server).UpdateAccountAsync(AccountId, Seller with { Profile = UserProfile.Buyer }, endSessions: true,
            CancellationToken.None);

        Assert.Equal($"[{RoleSeller}]", server.Find($"DELETE {AdminPath}/users/{AccountId}/role-mappings/realm").Body);
        Assert.Equal($"[{RoleBuyer}]", server.Find($"POST {AdminPath}/users/{AccountId}/role-mappings/realm").Body);
        Assert.Contains(server.Requests, request => request.Line == $"POST {AdminPath}/users/{AccountId}/logout");
    }

    [Fact]
    public async Task UpdateOfAnAccountDeletedInKeycloakIsIgnored()
    {
        var server = new FakeKeycloak();
        server.On($"PUT {AdminPath}/users/{AccountId}", HttpStatusCode.NotFound);

        await Provider(server).UpdateAccountAsync(AccountId, Seller, endSessions: true, CancellationToken.None);

        Assert.Equal($"PUT {AdminPath}/users/{AccountId}", server.Requests[^1].Line);
    }

    [Fact]
    public async Task UpdateToAnEmailInUseMeansEmailConflict()
    {
        var server = new FakeKeycloak();
        server.On($"PUT {AdminPath}/users/{AccountId}", HttpStatusCode.Conflict);

        var error = await Assert.ThrowsAsync<UserConflictException>(
            () => Provider(server).UpdateAccountAsync(AccountId, Seller, endSessions: false, CancellationToken.None));

        Assert.Equal("email", error.Field);
    }

    // REVIEW: DeleteAccountAsync: DELETE users/{id}; an account that no longer exists is not an error.

    [Fact]
    public async Task DeleteOfAMissingAccountIsNotAnError()
    {
        var server = new FakeKeycloak();
        server.On($"DELETE {AdminPath}/users/{AccountId}", HttpStatusCode.NotFound);

        await Provider(server).DeleteAccountAsync(AccountId, CancellationToken.None);
    }

    // REVIEW: Failures: Keycloak down, errors and refused service account -> IdentityProviderUnavailableException.

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task KeycloakErrorMeansUnavailable(HttpStatusCode status)
    {
        var server = new FakeKeycloak();
        server.On($"DELETE {AdminPath}/users/{AccountId}", status);

        await Assert.ThrowsAsync<IdentityProviderUnavailableException>(
            () => Provider(server).DeleteAccountAsync(AccountId, CancellationToken.None));
    }

    [Fact]
    public async Task RefusedServiceAccountMeansUnavailable()
    {
        var server = new FakeKeycloak();
        server.On("POST /realms/user-management/protocol/openid-connect/token", HttpStatusCode.Unauthorized);

        await Assert.ThrowsAsync<IdentityProviderUnavailableException>(
            () => Provider(server).DeleteAccountAsync(AccountId, CancellationToken.None));
    }

    [Fact]
    public async Task KeycloakDownMeansUnavailable()
    {
        var server = new FakeKeycloak { Down = true };

        await Assert.ThrowsAsync<IdentityProviderUnavailableException>(
            () => Provider(server).DeleteAccountAsync(AccountId, CancellationToken.None));
    }

    private static FakeKeycloak WithNewAccount(FakeKeycloak server, string roles)
    {
        server.On($"POST {AdminPath}/users", HttpStatusCode.Created, location: $"http://keycloak.test{AdminPath}/users/{AccountId}");
        server.On($"GET {AdminPath}/users/{AccountId}/role-mappings/realm", HttpStatusCode.OK, roles);
        server.On($"GET {AdminPath}/roles/seller", HttpStatusCode.OK, RoleSeller);
        return server;
    }

    private static KeycloakIdentityProvider Provider(FakeKeycloak server)
    {
        var settings = new KeycloakSettings("http://keycloak.test", "http://keycloak.test", "user-management",
            "user-management-api", "user-management-api", "api-secret", RequireHttpsMetadata: false);
        var http = new HttpClient(server) { BaseAddress = new Uri("http://keycloak.test/") };
        return new KeycloakIdentityProvider(http, new KeycloakAdminTokenSource(settings, TimeProvider.System), settings,
            NullLogger<KeycloakIdentityProvider>.Instance);
    }

    private sealed record RecordedRequest(string Line, string? Body, string? Authorization);

    // Answers by "METHOD /path". Each route can queue several answers; the last one repeats. Unknown routes
    // answer 204, except the token endpoint, which issues a new token each time.
    private sealed class FakeKeycloak : HttpMessageHandler
    {
        private readonly Dictionary<string, Queue<(HttpStatusCode Status, string? Body, string? Location)>> _answers = [];
        private int _tokens;

        public bool Down { get; init; }

        public List<RecordedRequest> Requests { get; } = [];

        public void On(string line, HttpStatusCode status, string? body = null, string? location = null)
        {
            if (!_answers.TryGetValue(line, out var queue))
            {
                _answers[line] = queue = new Queue<(HttpStatusCode, string?, string?)>();
            }

            queue.Enqueue((status, body, location));
        }

        public RecordedRequest Find(string line) => Requests.Last(request => request.Line == line);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Down)
            {
                throw new HttpRequestException("Connection refused.");
            }

            var line = $"{request.Method} {request.RequestUri!.AbsolutePath}";
            var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            Requests.Add(new RecordedRequest(line, body, request.Headers.Authorization?.ToString()));

            if (_answers.TryGetValue(line, out var queue) && queue.Count > 0)
            {
                var (status, answer, location) = queue.Count > 1 ? queue.Dequeue() : queue.Peek();
                var response = new HttpResponseMessage(status);
                if (answer is not null)
                {
                    response.Content = new StringContent(answer, Encoding.UTF8, "application/json");
                }

                if (location is not null)
                {
                    response.Headers.Location = new Uri(location);
                }

                return response;
            }

            if (line.EndsWith("/protocol/openid-connect/token"))
            {
                _tokens++;
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent($$"""{"access_token":"admin-token-{{_tokens}}","expires_in":300}""",
                        Encoding.UTF8, "application/json")
                };
            }

            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }
    }
}
