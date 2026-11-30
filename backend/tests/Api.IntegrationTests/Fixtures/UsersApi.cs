using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Api.IntegrationTests.Fixtures;

// Shared steps for the route tests that work on an existing user.
internal static class UsersApi
{
    // Meets the realm password policy: at least 8 characters and different from the e-mail.
    public const string TemporaryPassword = "Temp#2026";

    public static async Task<(Uri Location, JsonElement User)> CreateUserAsync(
        HttpClient client, string email = "person@example.test", string cpf = "01234567890", string profile = "seller")
    {
        using var response = await client.PostAsJsonAsync("/api/users",
            new { fullName = "Sample Person", email, cpf, profile, temporaryPassword = TemporaryPassword });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        return (response.Headers.Location, await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    // Same server, another person: replaces the default master token of the client.
    public static HttpClient SignedInAs(this HttpClient client, string? role, Guid? subject = null)
    {
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestTokens.Create(role, subject));
        return client;
    }

    public static HttpClient SignedOut(this HttpClient client)
    {
        client.DefaultRequestHeaders.Authorization = null;
        return client;
    }

    public static async Task<JsonElement> ReadProblemAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.ToString());
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal((int)expected, problem.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(problem.GetProperty("traceId").GetString()));
        return problem;
    }

    public static void AssertSingleError(JsonElement problem, string field, string message)
    {
        var error = Assert.Single(problem.GetProperty("errors").EnumerateObject());
        Assert.Equal(field, error.Name);
        Assert.Equal(message, Assert.Single(error.Value.EnumerateArray()).GetString());
    }
}
