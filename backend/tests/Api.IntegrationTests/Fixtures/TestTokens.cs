using System.Security.Cryptography;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Api.IntegrationTests.Fixtures;

// Access tokens shaped like Keycloak's (RS256, "sub", "roles", issuer and audience of the realm), signed with
// a key that exists only in the tests. ApiFactory hands the public half to the API in place of Keycloak's
// JWKS, so the real JwtBearer validation runs on every request.
internal static class TestTokens
{
    public const string PublicUrl = "https://keycloak.test";
    public const string Issuer = "https://keycloak.test/realms/user-management";
    public const string Audience = "user-management-api";

    public static readonly RsaSecurityKey SigningKey = new(RSA.Create(2048)) { KeyId = "test-signing-key" };

    // Subject of the default master client, so tests can tell "my own account" apart from others.
    public static readonly Guid MasterSubject = Guid.Parse("9d2f6c1e-5a4b-4c3d-8e7f-1a2b3c4d5e6f");

    public static string Create(
        string? role = "master",
        Guid? subject = null,
        DateTime? expires = null,
        string issuer = Issuer,
        string audience = Audience,
        SecurityKey? signingKey = null)
    {
        var now = DateTime.UtcNow;
        var expiresAt = expires ?? now.AddMinutes(5);
        var claims = new Dictionary<string, object>
        {
            ["sub"] = (subject ?? MasterSubject).ToString(),
            ["name"] = "Test User"
        };
        if (role is not null)
        {
            claims["roles"] = new[] { role };
        }

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            IssuedAt = expiresAt.AddMinutes(-10),
            NotBefore = expiresAt.AddMinutes(-10),
            Expires = expiresAt,
            Claims = claims,
            SigningCredentials = new SigningCredentials(signingKey ?? SigningKey, SecurityAlgorithms.RsaSha256)
        });
    }
}
