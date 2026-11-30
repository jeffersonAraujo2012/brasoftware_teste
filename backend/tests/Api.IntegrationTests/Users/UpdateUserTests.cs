using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Fixtures;
using Application.Users.Interfaces;
using Domain.Entities;
using Domain.Enums;
using Domain.ValueObjects;
using Infra.Persistence;
using Microsoft.Extensions.DependencyInjection;
using static Api.IntegrationTests.Fixtures.UsersApi;

namespace Api.IntegrationTests.Users;

[Collection("PostgreSQL")]
public sealed class UpdateUserTests(PostgresFixture postgres)
{
    private const string MissingId = "999999";

    private static readonly object ValidBody = new
    {
        fullName = "Sample Person", email = "person@example.test", cpf = "01234567890", status = "active", profile = "seller"
    };

    // REVIEW: 0. Authentication and authorization, before binding: JwtBearer validates the Keycloak token (401)
    // REVIEW:    and the ManageUsers policy accepts only master and manager (403).

    [Fact]
    public async Task WithoutTokenReturns401()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var response = await client.SignedOut().PutAsJsonAsync(location, ValidBody);

        await ReadProblemAsync(response, HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("buyer")]
    [InlineData("seller")]
    public async Task ProfilesThatOnlyReadReturn403(string role)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var response = await client.SignedInAs(role).PutAsJsonAsync(location, ValidBody);

        await ReadProblemAsync(response, HttpStatusCode.Forbidden);
    }

    // REVIEW: 1. Binding: route {id} -> long and JSON body -> UpdateUserRequest.
    // REVIEW:    Failures stop here: [ApiController] -> FromModelState -> 400.

    [Fact]
    public async Task NonNumericIdReturns400()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.PutAsJsonAsync("/api/users/not-a-number", ValidBody);

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        AssertSingleError(problem, "id", "The value is invalid.");
    }

    // REVIEW: 2. UsersController.Update reads the current user (GetUserQuery: 400 for a bad id, 404 when missing)
    // REVIEW:    and checks both profiles, the current and the new one: only a master edits masters or creates
    // REVIEW:    them (403). Then it builds the UpdateUserCommand and sends it through MediatR.

    [Fact]
    public async Task IdThatIsNotPositiveReturns400()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.PutAsJsonAsync("/api/users/0", ValidBody);

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        AssertSingleError(problem, "id", "'Id' must be greater than '0'.");
    }

    [Fact]
    public async Task MissingUserReturns404()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.PutAsJsonAsync($"/api/users/{MissingId}", ValidBody);

        var problem = await ReadProblemAsync(response, HttpStatusCode.NotFound);
        Assert.Equal("User was not found.", problem.GetProperty("title").GetString());
    }

    [Fact]
    public async Task ManagerCannotEditMaster()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client, profile: "master");

        using var response = await client.SignedInAs("manager").PutAsJsonAsync(location, ValidBody);

        var problem = await ReadProblemAsync(response, HttpStatusCode.Forbidden);
        Assert.Equal("Only a master can create, edit, or delete master users.", problem.GetProperty("title").GetString());
        Assert.Equal(UserProfile.Master, Assert.Single(factory.Identity.Accounts).Value.Account.Profile);
    }

    [Fact]
    public async Task ManagerCannotTurnSomeoneIntoMaster()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var response = await client.SignedInAs("manager").PutAsJsonAsync(location,
            new { fullName = "Sample Person", email = "person@example.test", cpf = "01234567890", status = "active", profile = "master" });

        await ReadProblemAsync(response, HttpStatusCode.Forbidden);
        Assert.Equal(UserProfile.Seller, Assert.Single(factory.Identity.Accounts).Value.Account.Profile);
    }

    [Fact]
    public async Task ManagerEditsUsersThatAreNotMasters()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var response = await client.SignedInAs("manager").PutAsJsonAsync(location,
            new { fullName = "Sample Person", email = "person@example.test", cpf = "01234567890", status = "active", profile = "buyer" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // REVIEW: 3. MediatR pipeline: ValidationBehavior (UpdateUserCommandValidator). Failures -> ApiExceptionHandler -> 400.

    [Fact]
    public async Task OmittedStatusReturns400()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var response = await client.PutAsJsonAsync(location,
            new { fullName = "Sample Person", email = "person@example.test", cpf = "01234567890", profile = "seller" });

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        AssertSingleError(problem, "status", "'Status' must not be empty.");
    }

    [Fact]
    public async Task OmittedProfileReturns400()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var response = await client.PutAsJsonAsync(location,
            new { fullName = "Sample Person", email = "person@example.test", cpf = "01234567890", status = "active" });

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        AssertSingleError(problem, "profile", "'Profile' must not be empty.");
    }

    // REVIEW: 4. UpdateUserCommandHandler: User.Update normalizes the fields, then the login account is updated
    // REVIEW:    (IIdentityProvider), ending its sessions when the user is deactivated or changes profile.
    // REVIEW:    Keycloak down -> 503 and nothing changes. Users without an account skip Keycloak.

    [Fact]
    public async Task UpdatesTheLoginAccount()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var response = await client.PutAsJsonAsync(location,
            new { fullName = " Updated Person ", email = " NEW@EXAMPLE.TEST ", cpf = "01234567890", status = "active", profile = "seller" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var account = Assert.Single(factory.Identity.Accounts).Value;
        Assert.Equal(new IdentityAccount("Updated Person", "new@example.test", UserProfile.Seller, Enabled: true), account.Account);
        Assert.Equal(0, account.SessionsEnded);
    }

    [Theory]
    [InlineData("inactive", "seller")]
    [InlineData("active", "buyer")]
    public async Task DeactivatingOrChangingProfileEndsTheSessions(string status, string profile)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var response = await client.PutAsJsonAsync(location,
            new { fullName = "Sample Person", email = "person@example.test", cpf = "01234567890", status, profile });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var account = Assert.Single(factory.Identity.Accounts).Value;
        Assert.Equal(status == "active", account.Account.Enabled);
        Assert.Equal(1, account.SessionsEnded);
    }

    [Fact]
    public async Task KeycloakUnavailableReturns503AndKeepsTheUser()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);
        factory.Identity.Unavailable = true;

        using var response = await client.PutAsJsonAsync(location,
            new { fullName = "Updated Person", email = "person@example.test", cpf = "01234567890", status = "active", profile = "seller" });

        await ReadProblemAsync(response, HttpStatusCode.ServiceUnavailable);
        factory.Identity.Unavailable = false;
        using var reloaded = await client.GetAsync(location);
        Assert.Equal("Sample Person", (await reloaded.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("fullName").GetString());
    }

    [Fact]
    public async Task UserWithoutLoginAccountIsUpdatedWithoutKeycloak()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var id = await InsertUserWithoutAccountAsync(factory);
        // Any call to Keycloak would fail the request.
        factory.Identity.Unavailable = true;

        using var response = await client.PutAsJsonAsync($"/api/users/{id}",
            new { fullName = "Seeded Person", email = "seeded@example.test", cpf = "52998224725", status = "inactive", profile = "buyer" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(factory.Identity.Accounts);
    }

    // REVIEW: 5. UserRepository.UpdateAsync -> PostgreSQL saves the changes.
    // REVIEW:    Unique index violations -> UserConflictException -> 409, after the login account gets its data back.

    [Fact]
    public async Task PersistsTheChanges()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var update = await client.PutAsJsonAsync(location,
            new { fullName = "Updated Person", email = "new@example.test", cpf = "52998224725", status = "inactive", profile = "manager" });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        using var reloaded = await client.GetAsync(location);
        var user = await reloaded.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Updated Person", user.GetProperty("fullName").GetString());
        Assert.Equal("new@example.test", user.GetProperty("email").GetString());
        Assert.Equal("52998224725", user.GetProperty("cpf").GetString());
        Assert.Equal("inactive", user.GetProperty("status").GetString());
        Assert.Equal("manager", user.GetProperty("profile").GetString());
    }

    [Theory]
    [InlineData("OTHER@EXAMPLE.TEST", "01234567890", "email")]
    [InlineData("person@example.test", "529.982.247-25", "cpf")]
    public async Task UpdateCollisionPreservesStoredUser(string email, string cpf, string field)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);
        await CreateUserAsync(client, "other@example.test", "52998224725");

        using var same = await client.PutAsJsonAsync(location,
            new { fullName = "Kept Profile", email = "PERSON@EXAMPLE.TEST", cpf = "012.345.678-90", status = "inactive", profile = "seller" });
        Assert.Equal(HttpStatusCode.OK, same.StatusCode);

        using var response = await client.PutAsJsonAsync(location,
            new { fullName = "Rejected Profile", email, cpf, status = "active", profile = "seller" });

        var problem = await ReadProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(field, problem.GetProperty("field").GetString());

        using var reloaded = await client.GetAsync(location);
        var user = await reloaded.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Kept Profile", user.GetProperty("fullName").GetString());
        Assert.Equal("person@example.test", user.GetProperty("email").GetString());
        Assert.Equal("01234567890", user.GetProperty("cpf").GetString());
        Assert.Equal("inactive", user.GetProperty("status").GetString());
    }

    [Fact]
    public async Task CpfConflictGivesTheLoginAccountItsDataBack()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);
        await CreateUserAsync(client, "other@example.test", "52998224725");

        using var response = await client.PutAsJsonAsync(location,
            new { fullName = "Rejected Name", email = "person@example.test", cpf = "52998224725", status = "active", profile = "buyer" });

        await ReadProblemAsync(response, HttpStatusCode.Conflict);
        var account = factory.Identity.Accounts.Values.Single(account => account.Account.Email == "person@example.test");
        Assert.Equal(new IdentityAccount("Sample Person", "person@example.test", UserProfile.Seller, Enabled: true), account.Account);
    }

    // REVIEW: 6. Back in UsersController.Update: 200 OK with the UserResponse body.

    [Fact]
    public async Task ReturnsTheNormalizedUserWithTheSameIdAndCreationDate()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, original) = await CreateUserAsync(client);

        using var response = await client.PutAsJsonAsync(location,
            new { fullName = " Updated Person ", email = " NEW@EXAMPLE.TEST ", cpf = "529.982.247-25", status = "inactive", profile = "buyer" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(original.GetProperty("id").GetInt64(), updated.GetProperty("id").GetInt64());
        Assert.Equal(original.GetProperty("createdAt").GetString(), updated.GetProperty("createdAt").GetString());
        Assert.Equal("Updated Person", updated.GetProperty("fullName").GetString());
        Assert.Equal("new@example.test", updated.GetProperty("email").GetString());
        Assert.Equal("52998224725", updated.GetProperty("cpf").GetString());
        Assert.Equal("inactive", updated.GetProperty("status").GetString());
        Assert.Equal("buyer", updated.GetProperty("profile").GetString());
    }

    // Users created before login existed, such as the seeded ones, have no account in Keycloak.
    private static async Task<long> InsertUserWithoutAccountAsync(ApiFactory factory)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<UserManagementDbContext>();
        var user = User.Create("Seeded Person", Email.Create("seeded@example.test"), Cpf.Create("01234567890"),
            new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc), UserStatus.Active, UserProfile.Seller);
        database.Users.Add(user);
        await database.SaveChangesAsync();
        return user.Id;
    }
}
