using System.Net.Http.Headers;
using Application.Users.Interfaces;
using Infra.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Api.IntegrationTests.Fixtures;

internal sealed class ApiFactory(PostgresFixture postgres, string connectionString) : WebApplicationFactory<Program>
{
    // Keycloak's place in the tests: login accounts live here, and tests read them to check the sync.
    public FakeIdentityProvider Identity { get; } = new();

    public static async Task<ApiFactory> CreateAsync(PostgresFixture postgres)
    {
        var factory = new ApiFactory(postgres, await postgres.CreateDatabaseAsync());
        try
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<UserManagementDbContext>();
            await database.Database.MigrateAsync();
            return factory;
        }
        catch
        {
            await factory.DisposeAsync();
            throw;
        }
    }

    // Each factory owns its database, so the database goes away with it, together with its pooled connections.
    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await postgres.DropDatabaseAsync(connectionString);
    }

    // Every client starts signed in as a master; tests about access replace or remove the header.
    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create());
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connectionString,
                // Development loads user-secrets, which may hold a real key: tests must never call OpenAI.
                ["OpenAI:ApiKey"] = "",
                // Tokens must carry the test issuer, and no master user is created on startup.
                ["Keycloak:PublicUrl"] = TestTokens.PublicUrl,
                ["Bootstrap:Master:Email"] = ""
            }));
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IIdentityProvider>();
            services.AddSingleton<IIdentityProvider>(Identity);

            // The signing keys come from the tests instead of Keycloak's JWKS endpoint; everything else in the
            // token validation (issuer, audience, lifetime, algorithm, roles) is the production setup.
            services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                var configuration = new OpenIdConnectConfiguration { Issuer = TestTokens.Issuer };
                configuration.SigningKeys.Add(TestTokens.SigningKey);
                options.ConfigurationManager = new StaticConfigurationManager<OpenIdConnectConfiguration>(configuration);
            });
        });
    }
}

internal static class AuthenticatedClients
{
    // Clients from factories made with WithWebHostBuilder do not go through ApiFactory.ConfigureClient.
    public static HttpClient CreateAuthenticatedClient(this WebApplicationFactory<Program> factory, string role = "master")
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(role));
        return client;
    }
}
