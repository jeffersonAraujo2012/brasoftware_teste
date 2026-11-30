using System.Net;
using Api.IntegrationTests.Fixtures;
using Domain.Entities;
using Domain.Enums;
using Domain.ValueObjects;
using Infra.Persistence;
using Microsoft.Extensions.DependencyInjection;
using static Api.IntegrationTests.Fixtures.UsersApi;

namespace Api.IntegrationTests.Users;

[Collection("PostgreSQL")]
public sealed class DeleteUserTests(PostgresFixture postgres)
{
    private const string MissingId = "999999";

    // REVIEW: 0. Authentication and authorization, before binding: JwtBearer validates the Keycloak token (401)
    // REVIEW:    and the DeleteUsers policy accepts only master (403).

    [Fact]
    public async Task WithoutTokenReturns401()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var response = await client.SignedOut().DeleteAsync(location);

        await ReadProblemAsync(response, HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("manager")]
    [InlineData("buyer")]
    [InlineData("seller")]
    public async Task OnlyMasterDeletes(string role)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var response = await client.SignedInAs(role).DeleteAsync(location);

        await ReadProblemAsync(response, HttpStatusCode.Forbidden);
        Assert.Single(factory.Identity.Accounts);
    }

    // REVIEW: 1. Binding: route {id} -> long. Failures stop here: [ApiController] -> FromModelState -> 400.

    [Fact]
    public async Task NonNumericIdReturns400()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.DeleteAsync("/api/users/not-a-number");

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        AssertSingleError(problem, "id", "The value is invalid.");
    }

    // REVIEW: 2. UsersController.Delete reads the user (GetUserQuery: 400 for a bad id, 404 when missing) and
    // REVIEW:    refuses to delete the account of whoever is asking (DeleteUserHandler, 403). Then it sends the
    // REVIEW:    DeleteUserCommand through MediatR.

    [Fact]
    public async Task IdThatIsNotPositiveReturns400()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.DeleteAsync("/api/users/0");

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        AssertSingleError(problem, "id", "'Id' must be greater than '0'.");
    }

    [Fact]
    public async Task MissingUserReturns404()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.DeleteAsync($"/api/users/{MissingId}");

        var problem = await ReadProblemAsync(response, HttpStatusCode.NotFound);
        Assert.Equal("User was not found.", problem.GetProperty("title").GetString());
    }

    [Fact]
    public async Task MasterCannotDeleteOwnAccount()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client, profile: "master");
        var ownAccount = Assert.Single(factory.Identity.Accounts).Key;

        using var response = await client.SignedInAs("master", ownAccount).DeleteAsync(location);

        var problem = await ReadProblemAsync(response, HttpStatusCode.Forbidden);
        Assert.Equal("You cannot delete your own account.", problem.GetProperty("title").GetString());
        Assert.Single(factory.Identity.Accounts);
    }

    // REVIEW: 3. MediatR pipeline: ValidationBehavior (DeleteUserCommandValidator); the id was already checked in step 2.
    // REVIEW: 4. DeleteUserCommandHandler deletes the login account first (IIdentityProvider).
    // REVIEW:    Keycloak down -> 503 and the user stays. Users without an account skip Keycloak.

    [Fact]
    public async Task DeletesTheLoginAccount()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var response = await client.DeleteAsync(location);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(factory.Identity.Accounts);
    }

    [Fact]
    public async Task KeycloakUnavailableReturns503AndKeepsTheUser()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);
        factory.Identity.Unavailable = true;

        using var response = await client.DeleteAsync(location);

        await ReadProblemAsync(response, HttpStatusCode.ServiceUnavailable);
        using var stillThere = await client.GetAsync(location);
        Assert.Equal(HttpStatusCode.OK, stillThere.StatusCode);
    }

    [Fact]
    public async Task UserWithoutLoginAccountIsDeletedWithoutKeycloak()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        long id;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<UserManagementDbContext>();
            var user = User.Create("Seeded Person", Email.Create("seeded@example.test"), Cpf.Create("01234567890"),
                new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc), UserStatus.Active, UserProfile.Seller);
            database.Users.Add(user);
            await database.SaveChangesAsync();
            id = user.Id;
        }

        factory.Identity.Unavailable = true;

        using var response = await client.DeleteAsync($"/api/users/{id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    // REVIEW: 5. UserRepository.DeleteAsync -> PostgreSQL removes the user.

    [Fact]
    public async Task DeletedUserIsNoLongerFound()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var deleted = await client.DeleteAsync(location);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);

        using var missing = await client.GetAsync(location);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    // REVIEW: 6. Back in UsersController.Delete: 204 No Content without a body.

    [Fact]
    public async Task Returns204WithEmptyBody()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var response = await client.DeleteAsync(location);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsByteArrayAsync());
    }
}
