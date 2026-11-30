using Api.Errors;
using Infra.Identity;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;

namespace Api.Security;

internal static class SecurityServiceCollectionExtensions
{
    // Access tokens are JWTs signed by Keycloak with its private RSA key (RS256). The API downloads the public
    // keys once from the realm's JWKS endpoint, caches them and checks every token locally: no call to Keycloak
    // per request. A token signed with an unknown key id makes the handler fetch the keys again, which covers
    // key rotation.
    public static IServiceCollection AddKeycloakAuthentication(this IServiceCollection services)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<KeycloakSettings>((options, keycloak) =>
            {
                options.MetadataAddress = keycloak.MetadataAddress;
                options.RequireHttpsMetadata = keycloak.RequireHttpsMetadata;
                // Keep the claim names of the token ("sub", "roles") instead of the long WS-Federation URIs.
                options.MapInboundClaims = false;
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidIssuer = keycloak.Issuer,
                    ValidAudience = keycloak.Audience,
                    ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
                    NameClaimType = "name",
                    RoleClaimType = "roles",
                    // Access tokens live 5 minutes; a small skew tolerates clocks that differ a little.
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
                // 401 and 403 use the same problem format and Content-Type as every other error of the API.
                options.Events = new JwtBearerEvents
                {
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        context.Response.Headers.WWWAuthenticate = context.AuthenticateFailure is null
                            ? "Bearer"
                            : "Bearer error=\"invalid_token\"";
                        await ApiProblemDetails.WriteAsync(context.HttpContext,
                            ApiProblemDetails.Create(context.HttpContext, StatusCodes.Status401Unauthorized,
                                "A valid access token is required."),
                            context.HttpContext.RequestAborted);
                    },
                    OnForbidden = context => ApiProblemDetails.WriteAsync(context.HttpContext,
                        ApiProblemDetails.Create(context.HttpContext, StatusCodes.Status403Forbidden,
                            "Your profile does not allow this operation."),
                        context.HttpContext.RequestAborted)
                };
            });

        // Every route declares its policy; there is no fallback policy, so unknown paths still answer 404.
        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.ReadUsers, policy => policy.RequireRole(Roles.Master, Roles.Manager, Roles.Buyer, Roles.Seller))
            .AddPolicy(Policies.ManageUsers, policy => policy.RequireRole(Roles.Master, Roles.Manager))
            .AddPolicy(Policies.DeleteUsers, policy => policy.RequireRole(Roles.Master));
        services.AddSingleton<IAuthorizationHandler, ManageProfileHandler>();
        services.AddSingleton<IAuthorizationHandler, DeleteUserHandler>();
        return services;
    }
}
