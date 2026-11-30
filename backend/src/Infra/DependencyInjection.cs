using System.ClientModel;
using System.ClientModel.Primitives;
using Application.Users.Interfaces;
using Infra.Ai;
using Infra.Identity;
using Infra.Persistence;
using Infra.Persistence.ReadServices;
using Infra.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenAI;
using OpenAI.Chat;

namespace Infra;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        services.AddDbContext<UserManagementDbContext>((provider, options) =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();
            var connectionString = configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("ConnectionStrings:DefaultConnection must be configured.");
            }

            options.UseNpgsql(connectionString, postgres =>
                postgres.EnableRetryOnFailure(maxRetryCount: 2, maxRetryDelay: TimeSpan.FromSeconds(1),
                    errorCodesToAdd: null));
        });
        services.AddScoped<IUserRepository, UserRepository>();
        services.AddScoped<IUserReadService, UserReadService>();

        services.AddSingleton(provider => KeycloakSettings.From(provider.GetRequiredService<IConfiguration>()));
        services.AddSingleton<KeycloakAdminTokenSource>();
        services.AddHttpClient<KeycloakIdentityProvider>((provider, client) =>
        {
            client.BaseAddress = new Uri(provider.GetRequiredService<KeycloakSettings>().InternalUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(10);
        });
        services.AddScoped<IIdentityProvider>(provider =>
            provider.GetRequiredService<KeycloakSettings>().CanManageAccounts
                ? provider.GetRequiredService<KeycloakIdentityProvider>()
                : new DisabledIdentityProvider());
        services.AddSingleton<IUserSearchInterpreter>(provider =>
        {
            var settings = OpenAiSettings.From(provider.GetRequiredService<IConfiguration>());
            if (!settings.IsConfigured)
            {
                return new DisabledUserSearchInterpreter();
            }

            // One retry and a short timeout: the API answers 503 instead of making
            // the person wait for a slow provider.
            var client = new ChatClient(settings.Model, new ApiKeyCredential(settings.ApiKey!), new OpenAIClientOptions
            {
                NetworkTimeout = settings.Timeout,
                RetryPolicy = new ClientRetryPolicy(maxRetries: 1)
            });
            return new OpenAiUserSearchInterpreter(client,
                provider.GetRequiredService<ILogger<OpenAiUserSearchInterpreter>>());
        });
        return services;
    }
}
