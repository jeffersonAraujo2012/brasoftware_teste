using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Fixtures;
using static Api.IntegrationTests.Fixtures.UsersApi;

namespace Api.IntegrationTests.Users;

[Collection("PostgreSQL")]
public sealed class UpdateUserTests(PostgresFixture postgres)
{
    private const string MissingId = "999999";

    private static readonly object ValidBody =
        new { fullName = "Sample Person", email = "person@example.test", cpf = "01234567890", status = "active" };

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

    // REVIEW: 2. UsersController.Update builds the UpdateUserCommand and sends it through MediatR.
    // REVIEW: 3. MediatR pipeline: ValidationBehavior (UpdateUserCommandValidator). Failures -> ApiExceptionHandler -> 400.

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
    public async Task OmittedStatusReturns400()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var response = await client.PutAsJsonAsync(location,
            new { fullName = "Sample Person", email = "person@example.test", cpf = "01234567890" });

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        AssertSingleError(problem, "status", "'Status' must not be empty.");
    }

    // REVIEW: 4. UpdateUserCommandHandler: UserNotFoundException when the repository finds nothing -> 404,
    // REVIEW:    then User.Update normalizes the editable fields.

    [Fact]
    public async Task MissingUserReturns404()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.PutAsJsonAsync($"/api/users/{MissingId}", ValidBody);

        var problem = await ReadProblemAsync(response, HttpStatusCode.NotFound);
        Assert.Equal("User was not found.", problem.GetProperty("title").GetString());
    }

    // REVIEW: 5. UserRepository.UpdateAsync -> PostgreSQL saves the changes.
    // REVIEW:    Unique index violations stop here: UserConflictException -> ApiExceptionHandler -> 409.

    [Fact]
    public async Task PersistsTheChanges()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, _) = await CreateUserAsync(client);

        using var update = await client.PutAsJsonAsync(location,
            new { fullName = "Updated Person", email = "new@example.test", cpf = "52998224725", status = "inactive" });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        using var reloaded = await client.GetAsync(location);
        var user = await reloaded.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Updated Person", user.GetProperty("fullName").GetString());
        Assert.Equal("new@example.test", user.GetProperty("email").GetString());
        Assert.Equal("52998224725", user.GetProperty("cpf").GetString());
        Assert.Equal("inactive", user.GetProperty("status").GetString());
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
            new { fullName = "Kept Profile", email = "PERSON@EXAMPLE.TEST", cpf = "012.345.678-90", status = "inactive" });
        Assert.Equal(HttpStatusCode.OK, same.StatusCode);

        using var response = await client.PutAsJsonAsync(location,
            new { fullName = "Rejected Profile", email, cpf, status = "active" });

        var problem = await ReadProblemAsync(response, HttpStatusCode.Conflict);
        Assert.Equal(field, problem.GetProperty("field").GetString());

        using var reloaded = await client.GetAsync(location);
        var user = await reloaded.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Kept Profile", user.GetProperty("fullName").GetString());
        Assert.Equal("person@example.test", user.GetProperty("email").GetString());
        Assert.Equal("01234567890", user.GetProperty("cpf").GetString());
        Assert.Equal("inactive", user.GetProperty("status").GetString());
    }

    // REVIEW: 6. Back in UsersController.Update: 200 OK with the UserResponse body.

    [Fact]
    public async Task ReturnsTheNormalizedUserWithTheSameIdAndCreationDate()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var (location, original) = await CreateUserAsync(client);

        using var response = await client.PutAsJsonAsync(location,
            new { fullName = " Updated Person ", email = " NEW@EXAMPLE.TEST ", cpf = "529.982.247-25", status = "inactive" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(original.GetProperty("id").GetInt64(), updated.GetProperty("id").GetInt64());
        Assert.Equal(original.GetProperty("createdAt").GetString(), updated.GetProperty("createdAt").GetString());
        Assert.Equal("Updated Person", updated.GetProperty("fullName").GetString());
        Assert.Equal("new@example.test", updated.GetProperty("email").GetString());
        Assert.Equal("52998224725", updated.GetProperty("cpf").GetString());
        Assert.Equal("inactive", updated.GetProperty("status").GetString());
    }
}
