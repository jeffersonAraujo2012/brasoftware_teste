using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Infra.Identity;
using Npgsql;

namespace Api.Seeding;

// Development tool, run with "dotnet Api.dll seed" (docker compose run --rm seed). It never runs with the API:
// 1. runs backend/scripts/seed-users.sql, which writes 10,000 fictitious users to the database;
// 2. gives each of them a Keycloak login account with the same password (Seed:Password), not temporary;
// 3. links each user to its account (identity_id), so editing or deleting them also updates Keycloak.
//
// Creating 10,000 accounts one by one would take tens of minutes, because Keycloak hashes every password with
// PBKDF2-SHA512 (210,000 iterations). Instead, the hash is computed once here and the accounts go in batches
// through the realm's partial import, which stores an already hashed credential. Every seeded account shares
// the same hash and salt: acceptable for test data only.
internal static class DevelopmentSeed
{
    public const string Command = "seed";

    private const int BatchSize = 500;
    private const int HashIterations = 210_000;
    private const string SeedEmailPattern = "%.seed.test";

    public static async Task<int> RunAsync(IServiceProvider services, IConfiguration configuration, CancellationToken cancellationToken)
    {
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("Seed");
        var keycloak = services.GetRequiredService<KeycloakSettings>();
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        var sqlFile = configuration["Seed:SqlFile"] ?? "/seed/seed-users.sql";
        var password = configuration["Seed:Password"];
        var adminUsername = configuration["Seed:KeycloakAdminUsername"] ?? "admin";
        var adminPassword = configuration["Seed:KeycloakAdminPassword"];

        if (string.IsNullOrWhiteSpace(connectionString) || string.IsNullOrEmpty(password) || string.IsNullOrEmpty(adminPassword))
        {
            logger.LogError("Set the connection string, SEED_PASSWORD and KEYCLOAK_ADMIN_PASSWORD before seeding.");
            return 1;
        }

        await using var database = new NpgsqlConnection(connectionString);
        await database.OpenAsync(cancellationToken);

        logger.LogInformation("Writing the seeded users from {SqlFile}...", sqlFile);
        await using (var script = new NpgsqlCommand(await File.ReadAllTextAsync(sqlFile, cancellationToken), database))
        {
            await script.ExecuteNonQueryAsync(cancellationToken);
        }

        var users = await ReadSeededUsersAsync(database, cancellationToken);
        logger.LogInformation("Creating {Count} Keycloak accounts in batches of {BatchSize}...", users.Count, BatchSize);

        var credential = HashedCredential(password);
        using var http = new HttpClient
        {
            BaseAddress = new Uri(keycloak.InternalUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromMinutes(5)
        };

        foreach (var batch in users.Chunk(BatchSize))
        {
            // The admin token lives one minute, so each batch gets a fresh one.
            var token = await AdminTokenAsync(http, adminUsername, adminPassword, cancellationToken);
            using var request = new HttpRequestMessage(HttpMethod.Post, $"admin/realms/{keycloak.Realm}/partialImport")
            {
                Content = JsonContent.Create(new PartialImport("OVERWRITE", [.. batch.Select(user => user.Account(credential))]))
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                logger.LogError("Keycloak refused the import ({StatusCode}): {Body}", (int)response.StatusCode,
                    await response.Content.ReadAsStringAsync(cancellationToken));
                return 1;
            }
        }

        await LinkAccountsAsync(database, users, cancellationToken);
        logger.LogInformation("Done: {Count} seeded users can sign in with SEED_PASSWORD.", users.Count);
        return 0;
    }

    private static async Task<List<SeededUser>> ReadSeededUsersAsync(NpgsqlConnection database, CancellationToken cancellationToken)
    {
        await using var query = new NpgsqlCommand(
            "SELECT full_name, email, status, profile FROM users WHERE email LIKE @pattern ORDER BY id", database);
        query.Parameters.AddWithValue("pattern", SeedEmailPattern);
        await using var reader = await query.ExecuteReaderAsync(cancellationToken);

        var users = new List<SeededUser>();
        while (await reader.ReadAsync(cancellationToken))
        {
            users.Add(new SeededUser(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)));
        }

        return users;
    }

    private static async Task LinkAccountsAsync(
        NpgsqlConnection database, List<SeededUser> users, CancellationToken cancellationToken)
    {
        await using var update = new NpgsqlCommand("""
            UPDATE users AS u SET identity_id = v.id
            FROM unnest(@emails, @ids) AS v(email, id)
            WHERE u.email = v.email
            """, database);
        update.Parameters.AddWithValue("emails", users.Select(user => user.Email).ToArray());
        update.Parameters.AddWithValue("ids", users.Select(user => user.IdentityId).ToArray());
        await update.ExecuteNonQueryAsync(cancellationToken);
    }

    // The same encoding Keycloak's pbkdf2-sha512 provider uses: 512-bit key, UTF-8 password, base64 value and salt.
    private static Credential HashedCredential(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(password), salt, HashIterations,
            HashAlgorithmName.SHA512, outputLength: 64);
        return new Credential(
            "password",
            JsonSerializer.Serialize(new { value = Convert.ToBase64String(hash), salt = Convert.ToBase64String(salt), additionalParameters = new { } }),
            JsonSerializer.Serialize(new { hashIterations = HashIterations, algorithm = "pbkdf2-sha512", additionalParameters = new { } }));
    }

    // The bootstrap administrator of the Keycloak console: partial import needs more than the API's service
    // account may do, and that account keeps only the permissions the API itself needs.
    private static async Task<string> AdminTokenAsync(
        HttpClient http, string username, string password, CancellationToken cancellationToken)
    {
        using var response = await http.PostAsync("realms/master/protocol/openid-connect/token",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "password",
                ["client_id"] = "admin-cli",
                ["username"] = username,
                ["password"] = password
            }), cancellationToken);
        response.EnsureSuccessStatusCode();
        var token = await response.Content.ReadFromJsonAsync<TokenResponse>(cancellationToken);
        return token!.AccessToken;
    }

    private sealed record SeededUser(string FullName, string Email, string Status, string Profile)
    {
        // Derived from the e-mail, so running the seed again overwrites the same accounts instead of adding new ones.
        public Guid IdentityId => new(MD5.HashData(Encoding.UTF8.GetBytes($"seed:{Email}")));

        public Account Account(Credential credential)
        {
            var (firstName, lastName) = KeycloakNames.Split(FullName);
            return new Account(IdentityId.ToString(), Email, Email, firstName, lastName, Status == "active",
                EmailVerified: true, RealmRoles: [Profile], Credentials: [credential]);
        }
    }

    private sealed record PartialImport(
        [property: JsonPropertyName("ifResourceExists")] string IfResourceExists,
        [property: JsonPropertyName("users")] Account[] Users);

    private sealed record Account(
        [property: JsonPropertyName("id")] string Id,
        [property: JsonPropertyName("username")] string Username,
        [property: JsonPropertyName("email")] string Email,
        [property: JsonPropertyName("firstName")] string FirstName,
        [property: JsonPropertyName("lastName")] string LastName,
        [property: JsonPropertyName("enabled")] bool Enabled,
        [property: JsonPropertyName("emailVerified")] bool EmailVerified,
        [property: JsonPropertyName("realmRoles")] string[] RealmRoles,
        [property: JsonPropertyName("credentials")] Credential[] Credentials);

    private sealed record Credential(
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("secretData")] string SecretData,
        [property: JsonPropertyName("credentialData")] string CredentialData);

    private sealed record TokenResponse([property: JsonPropertyName("access_token")] string AccessToken);
}
