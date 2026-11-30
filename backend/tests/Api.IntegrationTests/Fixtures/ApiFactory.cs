using Infra.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Api.IntegrationTests.Fixtures;

internal sealed class ApiFactory(PostgresFixture postgres, string connectionString) : WebApplicationFactory<Program>
{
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

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = connectionString,
                // Development loads user-secrets, which may hold a real key: tests must never call OpenAI.
                ["OpenAI:ApiKey"] = ""
            }));
    }
}
