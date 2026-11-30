using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Fixtures;
using Application.Exceptions;
using Application.Users.Interfaces;
using Application.Users.Queries.ListUsers;
using Domain.Entities;
using Domain.Enums;
using Domain.ValueObjects;
using Infra.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using static Api.IntegrationTests.Fixtures.UsersApi;

namespace Api.IntegrationTests.Users;

[Collection("PostgreSQL")]
public sealed class ListUsersTests(PostgresFixture postgres)
{
    private const int PageSizeDefault = 20;
    private const string AiUnavailableTitle = "The AI search is unavailable. Try again later or use the filters.";
    // 01:00 UTC on December 1 is still November 30 in Brasília, the business time zone.
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 1, 0, 0, TimeSpan.Zero);
    private static readonly Seed[] Seeds =
    [
        new(4, "Morgan Lee", "m@example.test", "11144477735", 2, UserStatus.Inactive),
        new(3, "Alex Brown", "a@example.test", "52998224725", 1, UserStatus.Active),
        new(2, "Alex Brown", "b@example.test", "01234567890", 3, UserStatus.Active),
        new(1, "Taylor Young", "z@example.test", "12345678909", 2, UserStatus.Inactive)
    ];

    // REVIEW: 0. Authentication and authorization, before binding: JwtBearer validates the Keycloak token (401)
    // REVIEW:    and the ReadUsers policy accepts every profile; a valid token without a profile gets 403.

    [Fact]
    public async Task WithoutTokenReturns401()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient().SignedOut();

        using var response = await client.GetAsync("/api/users");

        await ReadProblemAsync(response, HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("master")]
    [InlineData("manager")]
    [InlineData("buyer")]
    [InlineData("seller")]
    public async Task EveryProfileLists(string role)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient().SignedInAs(role);

        using var response = await client.GetAsync("/api/users");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task TokenWithoutProfileReturns403()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient().SignedInAs(role: null);

        using var response = await client.GetAsync("/api/users");

        await ReadProblemAsync(response, HttpStatusCode.Forbidden);
    }

    // REVIEW: 1. Binding: query string -> ListUsersRequest, which fills omitted parameters with the defaults.
    // REVIEW:    Failures stop here: [ApiController] -> FromModelState -> 400.

    [Theory]
    [InlineData("page=abc", "page")]
    [InlineData("page=", "page")]
    [InlineData("pageSize=abc", "pageSize")]
    public async Task NonNumericPagingReturns400(string query, string field)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"/api/users?{query}");

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        AssertSingleError(problem, field, "The value is invalid.");
    }

    [Theory]
    [InlineData("createdFrom=31/10/2026", "createdFrom")]
    [InlineData("createdTo=yesterday", "createdTo")]
    public async Task InvalidDateReturns400(string query, string field)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"/api/users?{query}");

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        AssertSingleError(problem, field, "The value is invalid.");
    }

    [Fact]
    public async Task DefaultsReturnPageOneWithNewestFirst()
    {
        await using var factory = await CreateSeededFactoryAsync();
        using var client = factory.CreateClient();

        var page = await ReadPageAsync(client);

        AssertMetadata(page, pageNumber: 1, pageSize: PageSizeDefault, totalItems: Seeds.Length, totalPages: (Seeds.Length + PageSizeDefault - 1) / PageSizeDefault);

        // Newest creation date first; users created on the same day come in insertion order.
        string[] expectedEmails =
        [
            "b@example.test", // created on Jan 3
            "z@example.test", // created on Jan 2, inserted first
            "m@example.test", // created on Jan 2, inserted last
            "a@example.test"  // created on Jan 1
        ];
        Assert.Equal(expectedEmails, ListedEmails(page));
    }

    // REVIEW: 2. UsersController.List builds the ListUsersQuery and sends it through MediatR.
    // REVIEW: 3. MediatR pipeline: ValidationBehavior (ListUsersQueryValidator). Failures -> ApiExceptionHandler -> 400.

    [Theory]
    [InlineData("page=0", "page", "'Page' must be greater than or equal to '1'.")]
    [InlineData("pageSize=0", "pageSize", "'Page Size' must be between 1 and 100. You entered 0.")]
    [InlineData("pageSize=101", "pageSize", "'Page Size' must be between 1 and 100. You entered 101.")]
    [InlineData("sortBy=", "sortBy", "'Sort By' must not be empty.")]
    [InlineData("sortBy=id", "sortBy", "Sort field must be fullName, email, cpf, createdAt, or status.")]
    [InlineData("sortDirection=", "sortDirection", "'Sort Direction' must not be empty.")]
    [InlineData("sortDirection=up", "sortDirection", "Sort direction must be asc or desc.")]
    [InlineData("status=Active", "status", "Status must be active or inactive.")]
    [InlineData("createdFrom=2026-10-02&createdTo=2026-10-01", "createdTo",
        "The end date must not be earlier than the start date.")]
    public async Task InvalidListParametersReturn400(string query, string field, string message)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"/api/users?{query}");

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        AssertSingleError(problem, field, message);
    }

    [Theory]
    [InlineData("aiText", ListUsersQuery.MaxAiTextLength, "AI text must have at most 200 characters.")]
    [InlineData("name", UserFilter.MaxNameLength, "Name must have at most 100 characters.")]
    [InlineData("email", UserFilter.MaxEmailLength, "E-mail must have at most 100 characters.")]
    public async Task TextLongerThanTheLimitReturns400(string field, int limit, string message)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"/api/users?{field}={new string('a', limit + 1)}");

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        AssertSingleError(problem, field, message);
    }

    [Fact]
    public async Task InvalidRequestDoesNotCallTheInterpreter()
    {
        var interpreter = new FakeInterpreter((_, _) => throw new InvalidOperationException("must not be called"));
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = WithInterpreter(factory, interpreter).CreateAuthenticatedClient();

        using var response = await client.GetAsync("/api/users?aiText=inactive%20users&page=0");

        await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        Assert.Equal(0, interpreter.Calls);
    }

    // REVIEW: 4. ListUsersQueryHandler: without aiText, the filter comes from the query string. With aiText, the
    // REVIEW:    interpreter gets the trimmed text and today's date, and its filter replaces the query string filters
    // REVIEW:    after passing the same validator. Unsupported or invalid filters -> UserSearchNotUnderstoodException -> 422.
    // REVIEW:    An unavailable interpreter -> UserSearchInterpreterUnavailableException -> 503.
    // REVIEW:    Finally, computes totalPages from totalItems and the page size.

    [Fact]
    public async Task WithoutAiTextAppliesTheQueryStringFilterWithoutCallingTheInterpreter()
    {
        var interpreter = new FakeInterpreter((_, _) => throw new InvalidOperationException("must not be called"));
        await using var factory = await CreateFilterSeededFactoryAsync();
        using var client = WithInterpreter(factory, interpreter).CreateAuthenticatedClient();

        var page = await ReadPageAsync(client, "?status=inactive&createdFrom=2026-10-01");

        Assert.Equal(["carla@store.test", "maria@store.test"], ListedEmails(page));
        Assert.Equal(0, interpreter.Calls);
    }

    [Fact]
    public async Task BlankAiTextIsIgnored()
    {
        var interpreter = new FakeInterpreter((_, _) => throw new InvalidOperationException("must not be called"));
        await using var factory = await CreateFilterSeededFactoryAsync();
        using var client = WithInterpreter(factory, interpreter).CreateAuthenticatedClient();

        var page = await ReadPageAsync(client, "?aiText=%20%20&name=maria");

        Assert.Equal(["maria@store.test"], ListedEmails(page));
        Assert.Equal(0, interpreter.Calls);
    }

    [Fact]
    public async Task SendsTheTrimmedAiTextAndTodayToTheInterpreter()
    {
        var interpreter = Understanding(new UserFilter());
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = WithInterpreter(factory, interpreter, new FixedTimeProvider(Now)).CreateAuthenticatedClient();

        await ReadPageAsync(client, "?aiText=%20%20inactive%20users%20%20");

        Assert.Equal("inactive users", interpreter.LastText);
        Assert.Equal(new DateOnly(2026, 11, 30), interpreter.LastToday);
    }

    [Fact]
    public async Task AppliesTheFilterUnderstoodByTheAi()
    {
        var filter = new UserFilter(Status: UserStatus.Inactive,
            CreatedFrom: new DateOnly(2026, 10, 1), CreatedTo: new DateOnly(2026, 10, 31));
        await using var factory = await CreateFilterSeededFactoryAsync();
        using var client = WithInterpreter(factory, Understanding(filter)).CreateAuthenticatedClient();

        var page = await ReadPageAsync(client, "?aiText=inactive%20users%20from%20October");

        Assert.Equal(["maria@store.test"], ListedEmails(page));
    }

    [Fact]
    public async Task AiTextReplacesTheQueryStringFilters()
    {
        var filter = new UserFilter(Email: "@partner");
        await using var factory = await CreateFilterSeededFactoryAsync();
        using var client = WithInterpreter(factory, Understanding(filter)).CreateAuthenticatedClient();

        var page = await ReadPageAsync(client,
            "?aiText=partner%20users&name=maria&status=inactive&createdFrom=2026-11-01&createdTo=2026-11-30");

        Assert.Equal(["joao@partner.test"], ListedEmails(page));
        var applied = page.GetProperty("filter");
        Assert.Equal(JsonValueKind.Null, applied.GetProperty("name").ValueKind);
        Assert.Equal("@partner", applied.GetProperty("email").GetString());
        Assert.Equal(JsonValueKind.Null, applied.GetProperty("status").ValueKind);
        Assert.Equal(JsonValueKind.Null, applied.GetProperty("createdFrom").ValueKind);
        Assert.Equal(JsonValueKind.Null, applied.GetProperty("createdTo").ValueKind);
    }

    [Fact]
    public async Task UnsupportedAiTextReturns422WithTheReason()
    {
        var interpreter = new FakeInterpreter((_, _) =>
            UserSearchInterpretation.Unsupported("Esta busca só lê dados."));
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = WithInterpreter(factory, interpreter).CreateAuthenticatedClient();

        using var response = await client.GetAsync("/api/users?aiText=delete%20inactive%20users");

        var problem = await ReadProblemAsync(response, HttpStatusCode.UnprocessableEntity);
        Assert.Equal("The search text could not be turned into a user filter.",
            problem.GetProperty("title").GetString());
        Assert.Equal("Esta busca só lê dados.", problem.GetProperty("reason").GetString());
    }

    [Theory]
    [MemberData(nameof(InvalidAiFilters))]
    public async Task InvalidFilterFromTheAiReturns422WithoutAReason(UserFilter filter)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = WithInterpreter(factory, Understanding(filter)).CreateAuthenticatedClient();

        using var response = await client.GetAsync("/api/users?aiText=users%20from%20October");

        var problem = await ReadProblemAsync(response, HttpStatusCode.UnprocessableEntity);
        Assert.Equal(JsonValueKind.Null, problem.GetProperty("reason").ValueKind);
    }

    public static TheoryData<UserFilter> InvalidAiFilters => new()
    {
        new UserFilter(CreatedFrom: new DateOnly(2026, 10, 31), CreatedTo: new DateOnly(2026, 10, 1)),
        new UserFilter(Name: new string('a', UserFilter.MaxNameLength + 1)),
        new UserFilter(Email: new string('a', UserFilter.MaxEmailLength + 1))
    };

    [Fact]
    public async Task UnavailableInterpreterReturns503()
    {
        var interpreter = new FakeInterpreter((_, _) =>
            throw new UserSearchInterpreterUnavailableException("provider down"));
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = WithInterpreter(factory, interpreter).CreateAuthenticatedClient();

        using var response = await client.GetAsync("/api/users?aiText=maria");

        var problem = await ReadProblemAsync(response, HttpStatusCode.ServiceUnavailable);
        Assert.Equal(AiUnavailableTitle, problem.GetProperty("title").GetString());
    }

    [Fact]
    public async Task WithoutAnApiKeyAiTextReturns503()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/users?aiText=maria");

        var problem = await ReadProblemAsync(response, HttpStatusCode.ServiceUnavailable);
        Assert.Equal(AiUnavailableTitle, problem.GetProperty("title").GetString());
    }

    [Fact]
    public async Task WithoutAnApiKeyTheQueryStringFiltersStillWork()
    {
        await using var factory = await CreateFilterSeededFactoryAsync();
        using var client = factory.CreateClient();

        var page = await ReadPageAsync(client, "?name=maria");

        Assert.Equal(["maria@store.test"], ListedEmails(page));
    }

    [Fact]
    public async Task EmptyListReturnsZeroPages()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        var page = await ReadPageAsync(client);

        AssertMetadata(page, pageNumber: 1, pageSize: PageSizeDefault, totalItems: 0, totalPages: 0);
        Assert.Empty(ListedEmails(page));
    }

    // REVIEW: 5. UserReadService -> PostgreSQL: filters (name and e-mail with ILIKE, as parameters, combined with AND;
    // REVIEW:    dates are whole days in Brasília, turned into UTC), sorts by the requested field, breaks ties by id ascending,
    // REVIEW:    and skips to the requested page.

    [Theory]
    [InlineData("name", "SILVA")]
    [InlineData("email", "@PARTNER")]
    public async Task TextFiltersIgnoreCase(string field, string value)
    {
        await using var factory = await CreateFilterSeededFactoryAsync();
        using var client = factory.CreateClient();

        var page = await ReadPageAsync(client, $"?{field}={Uri.EscapeDataString(value)}");

        Assert.Equal(["joao@partner.test"], ListedEmails(page));
    }

    [Theory]
    [InlineData("name", "partner")]
    [InlineData("email", "silva")]
    public async Task EachTextFilterLooksOnlyAtItsOwnField(string field, string value)
    {
        await using var factory = await CreateFilterSeededFactoryAsync();
        using var client = factory.CreateClient();

        var page = await ReadPageAsync(client, $"?{field}={value}");

        Assert.Empty(ListedEmails(page));
    }

    [Fact]
    public async Task NameAndEmailMustBothMatch()
    {
        await using var factory = await CreateFilterSeededFactoryAsync();
        using var client = factory.CreateClient();

        var page = await ReadPageAsync(client, "?name=a&email=store.test");

        // Carla, Maria and Paula have "a" in the name and a store.test e-mail; João's e-mail is partner.test.
        Assert.Equal(["carla@store.test", "maria@store.test", "paula_reis@store.test"], ListedEmails(page));
    }

    [Theory]
    [InlineData("name", "_", new[] { "paula_reis@store.test" })]
    [InlineData("name", "%", new string[0])]
    [InlineData("name", @"\", new string[0])]
    [InlineData("email", "_", new[] { "paula_reis@store.test" })]
    [InlineData("email", "%", new string[0])]
    [InlineData("email", @"\", new string[0])]
    public async Task TextFilterWildcardsAreMatchedLiterally(string field, string value, string[] expectedEmails)
    {
        await using var factory = await CreateFilterSeededFactoryAsync();
        using var client = factory.CreateClient();

        var page = await ReadPageAsync(client, $"?{field}={Uri.EscapeDataString(value)}");

        Assert.Equal(expectedEmails, ListedEmails(page));
    }

    [Fact]
    public async Task EndDateIncludesItsWholeDay()
    {
        await using var factory = await CreateFilterSeededFactoryAsync();
        using var client = factory.CreateClient();

        var page = await ReadPageAsync(client, "?createdTo=2026-10-31");

        Assert.Equal(["joao@partner.test", "maria@store.test", "paula_reis@store.test"], ListedEmails(page));
    }

    [Fact]
    public async Task StartDateBeginsAtMidnight()
    {
        await using var factory = await CreateFilterSeededFactoryAsync();
        using var client = factory.CreateClient();

        var page = await ReadPageAsync(client, "?createdFrom=2026-11-01");

        Assert.Equal(["carla@store.test"], ListedEmails(page));
    }

    [Fact]
    public async Task FilteredUsersFollowTheRequestedSortAndPaging()
    {
        await using var factory = await CreateFilterSeededFactoryAsync();
        using var client = factory.CreateClient();

        var page = await ReadPageAsync(client, "?email=store.test&sortBy=fullName&sortDirection=asc&page=2&pageSize=2");

        // store.test users by name: Carla Dias, Maria Souza, Paula_Reis.
        AssertMetadata(page, pageNumber: 2, pageSize: 2, totalItems: 3, totalPages: 2);
        Assert.Equal(["paula_reis@store.test"], ListedEmails(page));
    }

    // Ties on the sorted field always fall back to insertion order: z@, b@, a@, m@.
    public static TheoryData<string, string, string[]> SortCases => new()
    {
        // Both "Alex Brown" users tie, so b@ (inserted second) comes before a@ (inserted third).
        { "fullName", "asc", ["b@example.test", "a@example.test", "m@example.test", "z@example.test"] },
        { "fullName", "desc", ["z@example.test", "m@example.test", "b@example.test", "a@example.test"] },
        { "email", "asc", ["a@example.test", "b@example.test", "m@example.test", "z@example.test"] },
        { "email", "desc", ["z@example.test", "m@example.test", "b@example.test", "a@example.test"] },
        // CPFs: b@ 012..., m@ 111..., z@ 123..., a@ 529...
        { "cpf", "asc", ["b@example.test", "m@example.test", "z@example.test", "a@example.test"] },
        { "cpf", "desc", ["a@example.test", "z@example.test", "m@example.test", "b@example.test"] },
        // Creation days: a@ Jan 1, z@ and m@ Jan 2 (z@ inserted first), b@ Jan 3.
        { "createdAt", "asc", ["a@example.test", "z@example.test", "m@example.test", "b@example.test"] },
        { "createdAt", "desc", ["b@example.test", "z@example.test", "m@example.test", "a@example.test"] },
        // Status sorts as text: "active" (b@, a@) before "inactive" (z@, m@).
        { "status", "asc", ["b@example.test", "a@example.test", "z@example.test", "m@example.test"] },
        { "status", "desc", ["z@example.test", "m@example.test", "b@example.test", "a@example.test"] }
    };

    [Theory]
    [MemberData(nameof(SortCases))]
    public async Task SortsByRequestedFieldAndDirection(string field, string direction, string[] expectedEmails)
    {
        await using var factory = await CreateSeededFactoryAsync();
        using var client = factory.CreateClient();

        var page = await ReadPageAsync(client, $"?sortBy={field}&sortDirection={direction}");

        Assert.Equal(expectedEmails, ListedEmails(page));
    }

    [Theory]
    [InlineData("asc", 1)]
    [InlineData("desc", 3)]
    public async Task NameTiesKeepIdAscendingAcrossPages(string direction, int firstPage)
    {
        await using var factory = await CreateSeededFactoryAsync();
        using var client = factory.CreateClient();
        var query = $"?pageSize=1&sortBy=fullName&sortDirection={direction}";

        var first = await ReadPageAsync(client, $"{query}&page={firstPage}");
        var second = await ReadPageAsync(client, $"{query}&page={firstPage + 1}");

        // Both "Alex Brown" users tie on name; b@ was inserted before a@, so it comes first in either direction.
        Assert.Equal("b@example.test", Assert.Single(ListedEmails(first)));
        Assert.Equal("a@example.test", Assert.Single(ListedEmails(second)));
    }

    [Fact]
    public async Task ChangingPageSizeReturnsOnlyTheRequestedPage()
    {
        await using var factory = await CreateSeededFactoryAsync();
        using var client = factory.CreateClient();

        var page = await ReadPageAsync(client, "?page=2&pageSize=3");

        AssertMetadata(page, pageNumber: 2, pageSize: 3, totalItems: 4, totalPages: 2);

        // Default order is b@, z@, m@, a@; page 2 of size 3 holds only the fourth user.
        string[] expectedEmails = ["a@example.test"];
        Assert.Equal(expectedEmails, ListedEmails(page));
    }

    [Fact]
    public async Task FarPageReturnsEmptyItemsWithTotals()
    {
        await using var factory = await CreateSeededFactoryAsync();
        using var client = factory.CreateClient();

        var page = await ReadPageAsync(client, "?page=2147483647&pageSize=100");

        AssertMetadata(page, pageNumber: int.MaxValue, pageSize: 100, totalItems: 4, totalPages: 1);
        Assert.Empty(ListedEmails(page));
    }

    // REVIEW: 6. Back in UsersController.List: 200 OK with ListUsersResponse. The tests above check the metadata
    // REVIEW:    (AssertMetadata) and the items (ListedEmails); these check the applied filter and the user fields.

    [Fact]
    public async Task ReturnsTheAppliedFilterAndTheUserFields()
    {
        await using var factory = await CreateFilterSeededFactoryAsync();
        using var client = factory.CreateClient();

        var page = await ReadPageAsync(client,
            "?name=%20souza%20&email=%20store%20&status=inactive&createdFrom=2026-10-01&createdTo=2026-10-31");

        var applied = page.GetProperty("filter");
        Assert.Equal("souza", applied.GetProperty("name").GetString());
        Assert.Equal("store", applied.GetProperty("email").GetString());
        Assert.Equal("inactive", applied.GetProperty("status").GetString());
        Assert.Equal("2026-10-01", applied.GetProperty("createdFrom").GetString());
        Assert.Equal("2026-10-31", applied.GetProperty("createdTo").GetString());
        var user = Assert.Single(page.GetProperty("items").EnumerateArray());
        Assert.Equal("Maria Souza", user.GetProperty("fullName").GetString());
        Assert.Equal("maria@store.test", user.GetProperty("email").GetString());
        Assert.Equal("11144477735", user.GetProperty("cpf").GetString());
        Assert.Equal("inactive", user.GetProperty("status").GetString());
    }

    [Fact]
    public async Task ReturnsNullFilterFieldsWithoutFilters()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        var page = await ReadPageAsync(client);

        var applied = page.GetProperty("filter");
        foreach (var field in new[] { "name", "email", "status", "createdFrom", "createdTo" })
        {
            Assert.Equal(JsonValueKind.Null, applied.GetProperty(field).ValueKind);
        }
    }

    private static WebApplicationFactory<Program> WithInterpreter(
        ApiFactory factory, IUserSearchInterpreter interpreter, TimeProvider? clock = null)
        => factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.AddSingleton(interpreter);
            if (clock is not null)
            {
                services.AddSingleton(clock);
            }
        }));

    private static FakeInterpreter Understanding(UserFilter filter)
        => new((_, _) => UserSearchInterpretation.Understood(filter));

    // Newest first: Carla, João, Maria, Paula. João (23:30 on Oct 31) and Carla (00:00 on Nov 1) sit on each side
    // of midnight in Brasília, which is 03:00 UTC: in UTC both were created on Nov 1.
    private async Task<ApiFactory> CreateFilterSeededFactoryAsync()
    {
        DatedSeed[] seeds =
        [
            new("Paula_Reis", "paula_reis@store.test", "12345678909", new(2026, 9, 30, 12, 0, 0, DateTimeKind.Utc), UserStatus.Active),
            new("Maria Souza", "maria@store.test", "11144477735", new(2026, 10, 5, 12, 0, 0, DateTimeKind.Utc), UserStatus.Inactive),
            new("João Silva", "joao@partner.test", "52998224725", new(2026, 11, 1, 2, 30, 0, DateTimeKind.Utc), UserStatus.Active),
            new("Carla Dias", "carla@store.test", "01234567890", new(2026, 11, 1, 3, 0, 0, DateTimeKind.Utc), UserStatus.Inactive)
        ];
        var factory = await ApiFactory.CreateAsync(postgres);
        try
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<UserManagementDbContext>();
            foreach (var seed in seeds)
            {
                database.Users.Add(User.Create(seed.FullName, Email.Create(seed.Email), Cpf.Create(seed.Cpf),
                    seed.CreatedAt, seed.Status, UserProfile.Seller));
                await database.SaveChangesAsync();
            }

            return factory;
        }
        catch
        {
            await factory.DisposeAsync();
            throw;
        }
    }

    private async Task<ApiFactory> CreateSeededFactoryAsync()
    {
        var factory = await ApiFactory.CreateAsync(postgres);
        try
        {
            await using var scope = factory.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<UserManagementDbContext>();
            // Save one seed at a time so the database assigns identity values in insertion order.
            foreach (var seed in Seeds.OrderBy(seed => seed.InsertionOrder))
            {
                var user = User.Create(
                    seed.FullName,
                    Email.Create(seed.Email),
                    Cpf.Create(seed.Cpf),
                    new DateTime(2026, 1, seed.Day, 10, 0, 0, DateTimeKind.Utc),
                    seed.Status,
                    UserProfile.Seller);
                database.Users.Add(user);
                await database.SaveChangesAsync();
            }

            return factory;
        }
        catch
        {
            await factory.DisposeAsync();
            throw;
        }
    }

    private static async Task<JsonElement> ReadPageAsync(HttpClient client, string query = "")
    {
        using var response = await client.GetAsync($"/api/users{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static void AssertMetadata(JsonElement page, int pageNumber, int pageSize, int totalItems, int totalPages)
    {
        Assert.Equal(pageNumber, page.GetProperty("page").GetInt32());
        Assert.Equal(pageSize, page.GetProperty("pageSize").GetInt32());
        Assert.Equal(totalItems, page.GetProperty("totalItems").GetInt32());
        Assert.Equal(totalPages, page.GetProperty("totalPages").GetInt32());
    }

    private static IEnumerable<string> ListedEmails(JsonElement page)
        => page.GetProperty("items").EnumerateArray().Select(user => user.GetProperty("email").GetString()!);

    private sealed record Seed(int InsertionOrder, string FullName, string Email, string Cpf, int Day, UserStatus Status);

    private sealed record DatedSeed(string FullName, string Email, string Cpf, DateTime CreatedAt, UserStatus Status);

    private sealed class FakeInterpreter(Func<string, DateOnly, UserSearchInterpretation> interpret)
        : IUserSearchInterpreter
    {
        public int Calls { get; private set; }

        public string? LastText { get; private set; }

        public DateOnly? LastToday { get; private set; }

        public Task<UserSearchInterpretation> InterpretAsync(
            string text, DateOnly today, CancellationToken cancellationToken)
        {
            Calls++;
            LastText = text;
            LastToday = today;
            return Task.FromResult(interpret(text, today));
        }
    }
}
