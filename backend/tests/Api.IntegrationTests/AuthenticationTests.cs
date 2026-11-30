using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using Api.IntegrationTests.Fixtures;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using static Api.IntegrationTests.Fixtures.UsersApi;

namespace Api.IntegrationTests;

// What the API accepts as an access token: only a JWT signed with Keycloak's RSA key (RS256), issued by the realm
// for this API and still valid. Each test breaks one of these properties and expects 401.
[Collection("PostgreSQL")]
public sealed class AuthenticationTests(PostgresFixture postgres)
{
    [Fact]
    public async Task AcceptsAValidToken()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = WithToken(factory, TestTokens.Create());

        using var response = await client.GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task RejectsAnExpiredToken()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        // Beyond the 30-second clock skew the API tolerates.
        using var client = WithToken(factory, TestTokens.Create(expires: DateTime.UtcNow.AddMinutes(-1)));

        using var response = await client.GetAsync("/api/users");

        await AssertInvalidTokenAsync(response);
    }

    [Fact]
    public async Task RejectsATokenFromAnotherIssuer()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = WithToken(factory, TestTokens.Create(issuer: "https://keycloak.test/realms/other-realm"));

        using var response = await client.GetAsync("/api/users");

        await AssertInvalidTokenAsync(response);
    }

    [Fact]
    public async Task RejectsATokenForAnotherAudience()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = WithToken(factory, TestTokens.Create(audience: "another-api"));

        using var response = await client.GetAsync("/api/users");

        await AssertInvalidTokenAsync(response);
    }

    [Fact]
    public async Task RejectsATokenSignedWithAnotherKey()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        var otherKey = new RsaSecurityKey(RSA.Create(2048)) { KeyId = TestTokens.SigningKey.KeyId };
        using var client = WithToken(factory, TestTokens.Create(signingKey: otherKey));

        using var response = await client.GetAsync("/api/users");

        await AssertInvalidTokenAsync(response);
    }

    [Fact]
    public async Task RejectsATokenSignedWithASharedSecret()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        // HS256 instead of RS256: the API knows only Keycloak's public RSA keys and accepts only RS256, so a token
        // signed with a shared secret is never valid, whatever the secret.
        var secret = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(new string('k', 64)));
        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = TestTokens.Issuer,
            Audience = TestTokens.Audience,
            Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = new Dictionary<string, object> { ["sub"] = Guid.NewGuid().ToString(), ["roles"] = new[] { "master" } },
            SigningCredentials = new SigningCredentials(secret, SecurityAlgorithms.HmacSha256)
        });
        using var client = WithToken(factory, token);

        using var response = await client.GetAsync("/api/users");

        await AssertInvalidTokenAsync(response);
    }

    [Fact]
    public async Task RejectsTextThatIsNotAToken()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = WithToken(factory, "not-a-jwt");

        using var response = await client.GetAsync("/api/users");

        await AssertInvalidTokenAsync(response);
    }

    private static HttpClient WithToken(ApiFactory factory, string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static async Task AssertInvalidTokenAsync(HttpResponseMessage response)
    {
        var problem = await ReadProblemAsync(response, HttpStatusCode.Unauthorized);
        Assert.Equal("A valid access token is required.", problem.GetProperty("title").GetString());
        Assert.Equal("Bearer error=\"invalid_token\"", response.Headers.WwwAuthenticate.ToString());
    }
}
