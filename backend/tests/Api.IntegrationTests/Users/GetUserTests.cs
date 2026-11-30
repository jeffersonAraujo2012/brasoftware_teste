using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Fixtures;
using Application.Users.DTOs;
using Application.Users.Interfaces;
using Application.Users.Queries.ListUsers;
using Infra.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using static Api.IntegrationTests.Fixtures.UsersApi;

namespace Api.IntegrationTests.Users;

[Collection("PostgreSQL")]
public sealed class GetUserTests(PostgresFixture postgres)
{
    private const string MissingId = "999999";

    // REVIEW: 0. Authentication and authorization, before binding: JwtBearer validates the Keycloak token (401)
    // REVIEW:    and the ReadUsers policy accepts every profile.

    [Fact]
    public async Task WithoutTokenReturns401()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var response = await client.SignedOut().GetAsync(location);

        await ReadProblemAsync(response, HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("master")]
    [InlineData("manager")]
    [InlineData("buyer")]
    [InlineData("seller")]
    public async Task EveryProfileReads(string role)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var response = await client.SignedInAs(role).GetAsync(location);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // REVIEW: 1. Binding: route {id} -> long. Failures stop here: [ApiController] -> FromModelState -> 400.

    [Fact]
    public async Task NonNumericIdReturns400()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/users/not-a-number");

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        AssertSingleError(problem, "id", "The value is invalid.");
    }

    // REVIEW: 2. UsersController.GetById builds the GetUserQuery and sends it through MediatR.
    // REVIEW: 3. MediatR pipeline: ValidationBehavior (GetUserQueryValidator). Failures -> ApiExceptionHandler -> 400.

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public async Task IdThatIsNotPositiveReturns400(string id)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"/api/users/{id}");

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        AssertSingleError(problem, "id", "'Id' must be greater than '0'.");
    }

    // REVIEW: 4. GetUserQueryHandler: UserNotFoundException when the read service finds nothing -> 404.

    [Fact]
    public async Task MissingUserReturns404()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"/api/users/{MissingId}");

        var problem = await ReadProblemAsync(response, HttpStatusCode.NotFound);
        Assert.Equal("User was not found.", problem.GetProperty("title").GetString());
    }

    // REVIEW: 5. UserReadService -> PostgreSQL. Unexpected failures -> ApiExceptionHandler -> generic 500.

    [Fact]
    public async Task ReadRecoversAfterPostgresClosesPooledConnection()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        var (location, created) = await CreateUserAsync(client);
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<UserManagementDbContext>();

        var terminated = await postgres.TerminateDatabaseConnectionsAsync(database.Database.GetConnectionString()!);
        Assert.True(terminated > 0);

        using var response = await client.GetAsync(location);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var recovered = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(created.GetProperty("id").GetInt64(), recovered.GetProperty("id").GetInt64());
    }

    [Fact]
    public async Task UnexpectedErrorReturnsGenericProblem()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        await using var failingFactory = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IUserReadService>();
            services.AddScoped<IUserReadService, FailingReadService>();
        }));
        using var client = failingFactory.CreateAuthenticatedClient();

        using var response = await client.GetAsync($"/api/users/{MissingId}");

        var problem = await ReadProblemAsync(response, HttpStatusCode.InternalServerError);
        Assert.Equal("An unexpected error occurred.", problem.GetProperty("title").GetString());
        Assert.DoesNotContain("probe-internal-error", await response.Content.ReadAsStringAsync());
    }

    // REVIEW: 6. Back in UsersController.GetById: 200 OK with the UserResponse body.

    [Fact]
    public async Task ReturnsTheStoredUser()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, created) = await CreateUserAsync(client);

        using var response = await client.GetAsync(location);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var found = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(created.GetProperty("id").GetInt64(), found.GetProperty("id").GetInt64());
        Assert.Equal("Sample Person", found.GetProperty("fullName").GetString());
        Assert.Equal("person@example.test", found.GetProperty("email").GetString());
        Assert.Equal("01234567890", found.GetProperty("cpf").GetString());
        Assert.Equal("active", found.GetProperty("status").GetString());
        Assert.Equal("seller", found.GetProperty("profile").GetString());
        Assert.Equal(created.GetProperty("createdAt").GetString(), found.GetProperty("createdAt").GetString());
    }

    private sealed class FailingReadService : IUserReadService
    {
        public Task<UserDto?> GetByIdAsync(long id, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("probe-internal-error");

        public Task<(IReadOnlyList<UserDto> Items, int TotalItems)> ListAsync(
            UserFilter filter, int page, int pageSize, UserSortField sortField, SortDirection sortDirection,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }
}
