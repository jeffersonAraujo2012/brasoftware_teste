using Microsoft.Extensions.Configuration;

namespace Infra.Identity;

// Read from the "Keycloak" section. Only AdminClientSecret has no default: it comes from user-secrets locally
// and from an environment variable (Keycloak__AdminClientSecret) in containers.
public sealed record KeycloakSettings(
    string PublicUrl,
    string InternalUrl,
    string Realm,
    string Audience,
    string AdminClientId,
    string? AdminClientSecret,
    bool RequireHttpsMetadata)
{
    public const string SectionName = "Keycloak";
    public const string DefaultPublicUrl = "http://localhost:8180";
    public const string DefaultRealm = "user-management";
    public const string DefaultAudience = "user-management-api";
    public const string DefaultAdminClientId = "user-management-api";

    // The address in the "iss" claim: always the public one, the address the browser uses.
    public string Issuer => $"{PublicUrl.TrimEnd('/')}/realms/{Realm}";

    // Discovery and signing keys are read through the internal address when there is one (inside Docker).
    public string MetadataAddress => $"{InternalUrl.TrimEnd('/')}/realms/{Realm}/.well-known/openid-configuration";

    public bool CanManageAccounts => !string.IsNullOrWhiteSpace(AdminClientSecret);

    public static KeycloakSettings From(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var publicUrl = Value(section["PublicUrl"], DefaultPublicUrl);
        return new KeycloakSettings(
            publicUrl,
            Value(section["InternalUrl"], publicUrl),
            Value(section["Realm"], DefaultRealm),
            Value(section["Audience"], DefaultAudience),
            Value(section["AdminClientId"], DefaultAdminClientId),
            section["AdminClientSecret"],
            bool.TryParse(section["RequireHttpsMetadata"], out var requireHttps) && requireHttps);
    }

    private static string Value(string? configured, string fallback)
        => string.IsNullOrWhiteSpace(configured) ? fallback : configured;
}
