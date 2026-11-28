using System.Net;
using Api.IntegrationTests.Fixtures;
using static Api.IntegrationTests.Fixtures.UsersApi;

namespace Api.IntegrationTests.Users;

[Collection("PostgreSQL")]
public sealed class DeleteUserTests(PostgresFixture postgres)
{
    private const string MissingId = "999999";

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

    // REVIEW: 2. UsersController.Delete builds the DeleteUserCommand and sends it through MediatR.
    // REVIEW: 3. MediatR pipeline: ValidationBehavior (DeleteUserCommandValidator). Failures -> ApiExceptionHandler -> 400.

    [Fact]
    public async Task IdThatIsNotPositiveReturns400()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.DeleteAsync("/api/users/0");

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        AssertSingleError(problem, "id", "'Id' must be greater than '0'.");
    }

    // REVIEW: 4. DeleteUserCommandHandler: UserNotFoundException when the repository finds nothing -> 404.

    [Fact]
    public async Task MissingUserReturns404()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.DeleteAsync($"/api/users/{MissingId}");

        var problem = await ReadProblemAsync(response, HttpStatusCode.NotFound);
        Assert.Equal("User was not found.", problem.GetProperty("title").GetString());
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
