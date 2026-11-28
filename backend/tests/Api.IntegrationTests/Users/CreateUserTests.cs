using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Api.IntegrationTests.Fixtures;
using Domain.Enums;
using Domain.ValueObjects;
using Infra.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Api.IntegrationTests.Users;

[Collection("PostgreSQL")]
public sealed class CreateUserTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset CreatedAt = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    // REVIEW: 1. Model binding: JSON body -> CreateUserRequest (System.Text.Json + UserStatusJsonConverter).
    // REVIEW:    Failures stop here: [ApiController] -> ApiProblemDetails.FromModelState -> 400.

    [Theory]
    [InlineData("{")]
    [InlineData("{\"fullName\":")]
    [InlineData("{\"fullName\":\"Sample Person\",")]
    public async Task MalformedJsonReturnsOnlyBodyError(string json)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await PostRawJsonAsync(client, json);

        var errors = await ReadValidationErrorsAsync(response);
        AssertSingleError(errors, "body", "The request body is not valid JSON.");
    }

    [Fact]
    public async Task WrongJsonTypeReturnsGenericFieldErrorWithoutSerializerDetails()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await PostRawJsonAsync(client, "{\"fullName\":123}");

        var errors = await ReadValidationErrorsAsync(response);
        AssertSingleError(errors, "fullName", "The value is invalid.");
    }

    [Theory]
    [InlineData("{\"status\":42}")]
    [InlineData("{\"status\":\"ACTIVE\"}")]
    [InlineData("{\"status\":\"pending\"}")]
    public async Task InvalidStatusReturnsOnlyStatusErrorWithContractMessage(string json)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await PostRawJsonAsync(client, json);

        var errors = await ReadValidationErrorsAsync(response);
        AssertSingleError(errors, "status", "Status must be active or inactive.");
    }

    [Fact]
    public async Task OmittedStatusDefaultsToActive()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/users",
            new { fullName = "Sample Person", email = "person@example.test", cpf = "01234567890" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var user = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("active", user.GetProperty("status").GetString());
    }

    [Fact]
    public async Task CreateIgnoresServerManagedFields()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = CreateTimedClient(factory);
        const long suppliedId = 999;

        using var response = await client.PostAsJsonAsync("/api/users", new
        {
            id = suppliedId,
            fullName = "Sample Person",
            email = "person@example.test",
            cpf = "01234567890",
            createdAt = "2000-01-01T00:00:00Z",
            status = "inactive"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var user = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.NotEqual(suppliedId, user.GetProperty("id").GetInt64());
        Assert.Equal("2026-01-01T10:00:00Z", user.GetProperty("createdAt").GetString());
        Assert.Equal("inactive", user.GetProperty("status").GetString());
    }

    // REVIEW: 2. UsersController.Create builds the CreateUserCommand and sends it through MediatR.
    // REVIEW: 3. MediatR pipeline: LoggingBehavior -> ValidationBehavior (CreateUserCommandValidator).
    // REVIEW:    Failures stop here: ValidationException -> ApiExceptionHandler -> 400.

    [Fact]
    public async Task InvalidCreateReturnsFieldErrors()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/api/users",
            new { fullName = "", email = "person@example.test", cpf = "01234567891", status = (string?)null });

        var errors = await ReadValidationErrorsAsync(response);
        Assert.True(errors.TryGetProperty("fullName", out _));
        Assert.True(errors.TryGetProperty("cpf", out _));
        Assert.True(errors.TryGetProperty("status", out _));
    }

    [Fact]
    public async Task BuiltInValidationMessagesStayInEnglishRegardlessOfServerCulture()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        var originalCulture = CultureInfo.CurrentUICulture;
        // The in-memory server runs on this execution context, so it sees this culture while handling the request.
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pt-BR");
        try
        {
            using var response = await client.PostAsJsonAsync("/api/users",
                new { fullName = "", email = "person@example.test", cpf = "01234567890" });

            var errors = await ReadValidationErrorsAsync(response);
            AssertSingleError(errors, "fullName", "'Full Name' must not be empty.");
        }
        finally
        {
            CultureInfo.CurrentUICulture = originalCulture;
        }
    }

    // REVIEW: 4. CreateUserCommandHandler: reads the clock (TimeProvider) and builds the user with User.Create,
    // REVIEW:    which normalizes the name, Email and Cpf.
    // REVIEW: 5. UserRepository.AddAsync -> PostgreSQL saves the user and generates the identity id.

    [Fact]
    public async Task PersistsTheNormalizedUserWithTheServerClock()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = CreateTimedClient(factory);

        using var response = await client.PostAsJsonAsync("/api/users", new
        {
            fullName = " Sample Person ",
            email = " PERSON@EXAMPLE.TEST ",
            cpf = "012.345.678-90",
            status = "inactive"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetInt64();
        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<UserManagementDbContext>();
        var stored = await database.Users.AsNoTracking().SingleAsync(user => user.Id == id);
        Assert.Equal("Sample Person", stored.FullName);
        Assert.Equal("person@example.test", stored.Email.Value);
        Assert.Equal("01234567890", stored.Cpf.Value);
        Assert.Equal(UserStatus.Inactive, stored.Status);
        Assert.Equal(CreatedAt.UtcDateTime, stored.CreatedAt);
    }

    [Fact]
    public async Task CreatedTimestampMatchesTheValueReadFromPostgres()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        // PostgreSQL keeps microseconds; the handler drops the extra 100-nanosecond tick before saving.
        var clock = new FixedTimeProvider(CreatedAt.AddTicks(1_234_569));
        await using var timedFactory = factory.WithWebHostBuilder(builder => builder.ConfigureServices(
            services => services.AddSingleton<TimeProvider>(clock)));
        using var client = timedFactory.CreateClient();

        using var created = await client.PostAsJsonAsync("/api/users",
            new { fullName = "Sample Person", email = "person@example.test", cpf = "01234567890" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var createdUser = await created.Content.ReadFromJsonAsync<JsonElement>();
        using var reloaded = await client.GetAsync(created.Headers.Location);
        var persistedUser = await reloaded.Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("2026-01-01T10:00:00.123456Z", persistedUser.GetProperty("createdAt").GetString());
        Assert.Equal(persistedUser.GetProperty("createdAt").GetString(), createdUser.GetProperty("createdAt").GetString());
    }

    // REVIEW:    Unique index violations stop here: UserConflictException -> ApiExceptionHandler -> 409.

    [Theory]
    [InlineData("PERSON@EXAMPLE.TEST", "12345678909", "email")]
    [InlineData("other@example.test", "012.345.678-90", "cpf")]
    public async Task CreateCollisionReturns409(string email, string cpf, string field)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var created = await client.PostAsJsonAsync("/api/users",
            new { fullName = "Sample Person", email = "person@example.test", cpf = "01234567890" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using var response = await client.PostAsJsonAsync("/api/users",
            new { fullName = "Other Person", email, cpf });

        await AssertConflictAsync(response, field);
    }

    [Fact]
    public async Task ConcurrentCreatesWithSameCpfAcceptExactlyOne()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        const string cpf = "01234567890";
        var storedCpf = Cpf.Create(cpf);

        var requests = await Task.WhenAll(
            client.PostAsJsonAsync("/api/users", new { fullName = "First", email = "first@example.test", cpf }),
            client.PostAsJsonAsync("/api/users", new { fullName = "Second", email = "second@example.test", cpf }));

        using var first = requests[0];
        using var second = requests[1];
        Assert.Single(requests, response => response.StatusCode == HttpStatusCode.Created);
        await AssertConflictAsync(Assert.Single(requests, response => response.StatusCode == HttpStatusCode.Conflict), "cpf");

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<UserManagementDbContext>();
        Assert.Equal(1, await database.Users.CountAsync(user => user.Cpf == storedCpf));
    }

    [Fact]
    public async Task ConcurrentCreatesWithSameEmailAcceptExactlyOne()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();
        // Different casing reaches the database as the same normalized address, so the unique index must reject one.
        const string email = "person@example.test";
        var storedEmail = Email.Create(email);

        var requests = await Task.WhenAll(
            client.PostAsJsonAsync("/api/users", new { fullName = "First", email, cpf = "01234567890" }),
            client.PostAsJsonAsync("/api/users", new { fullName = "Second", email = "PERSON@EXAMPLE.TEST", cpf = "52998224725" }));

        using var first = requests[0];
        using var second = requests[1];
        Assert.Single(requests, response => response.StatusCode == HttpStatusCode.Created);
        await AssertConflictAsync(Assert.Single(requests, response => response.StatusCode == HttpStatusCode.Conflict), "email");

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<UserManagementDbContext>();
        Assert.Equal(1, await database.Users.CountAsync(user => user.Email == storedEmail));
    }

    // REVIEW: 6. Back in UsersController.Create: 201 Created with Location and the UserResponse body.

    [Fact]
    public async Task CreateReturns201LocationAndNormalizedUser()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = CreateTimedClient(factory);

        using var response = await client.PostAsJsonAsync("/api/users",
            new { fullName = " Sample Person ", email = " PERSON@EXAMPLE.TEST ", cpf = "012.345.678-90" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var user = await response.Content.ReadFromJsonAsync<JsonElement>();
        var id = user.GetProperty("id").GetInt64();
        Assert.True(id > 0);
        Assert.Equal($"/api/users/{id}", response.Headers.Location?.OriginalString);
        Assert.Equal("Sample Person", user.GetProperty("fullName").GetString());
        Assert.Equal("person@example.test", user.GetProperty("email").GetString());
        Assert.Equal("01234567890", user.GetProperty("cpf").GetString());
        Assert.Equal("active", user.GetProperty("status").GetString());
        Assert.Equal("2026-01-01T10:00:00Z", user.GetProperty("createdAt").GetString());
    }

    private static HttpClient CreateTimedClient(ApiFactory factory) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddSingleton<TimeProvider>(new FixedTimeProvider(CreatedAt)))).CreateClient();

    private static async Task<HttpResponseMessage> PostRawJsonAsync(HttpClient client, string json)
    {
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        return await client.PostAsync("/api/users", content);
    }

    private static async Task<JsonElement> ReadValidationErrorsAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.ToString());
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
        return problem.GetProperty("errors");
    }

    private static void AssertSingleError(JsonElement errors, string field, string message)
    {
        var error = Assert.Single(errors.EnumerateObject());
        Assert.Equal(field, error.Name);
        Assert.Equal(message, Assert.Single(error.Value.EnumerateArray()).GetString());
    }

    private static async Task AssertConflictAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.ToString());
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(field, problem.GetProperty("field").GetString());
    }
}
