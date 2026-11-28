using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Fixtures;
using Domain.Entities;
using Domain.Enums;
using Domain.ValueObjects;
using Infra.Persistence;
using Microsoft.Extensions.DependencyInjection;
using static Api.IntegrationTests.Fixtures.UsersApi;

namespace Api.IntegrationTests.Users;

[Collection("PostgreSQL")]
public sealed class ListUsersTests(PostgresFixture postgres)
{
    private const int PageSizeDefault = 20;
    private static readonly Seed[] Seeds =
    [
        new(4, "Morgan Lee", "m@example.test", "11144477735", 2, UserStatus.Inactive),
        new(3, "Alex Brown", "a@example.test", "52998224725", 1, UserStatus.Active),
        new(2, "Alex Brown", "b@example.test", "01234567890", 3, UserStatus.Active),
        new(1, "Taylor Young", "z@example.test", "12345678909", 2, UserStatus.Inactive)
    ];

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
    public async Task InvalidListParametersReturn400(string query, string field, string message)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"/api/users?{query}");

        var problem = await ReadProblemAsync(response, HttpStatusCode.BadRequest);
        AssertSingleError(problem, field, message);
    }

    // REVIEW: 4. ListUsersQueryHandler: computes totalPages from totalItems and the page size.

    [Fact]
    public async Task EmptyListReturnsZeroPages()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        using var client = factory.CreateClient();

        var page = await ReadPageAsync(client);

        AssertMetadata(page, pageNumber: 1, pageSize: PageSizeDefault, totalItems: 0, totalPages: 0);
        Assert.Empty(ListedEmails(page));
    }

    // REVIEW: 5. UserReadService -> PostgreSQL: sorts by the requested field, breaks ties by id ascending,
    // REVIEW:    and skips to the requested page.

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

    // REVIEW: 6. Back in UsersController.List: 200 OK with ListUsersResponse. Every test above checks the
    // REVIEW:    response metadata (AssertMetadata) and items (ListedEmails), so this step has no test of its own.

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
                    seed.Status);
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
}
