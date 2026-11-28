using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Api.IntegrationTests.Fixtures;

// Shared steps for the route tests that work on an existing user.
internal static class UsersApi
{
    public static async Task<(Uri Location, JsonElement User)> CreateUserAsync(
        HttpClient client, string email = "person@example.test", string cpf = "01234567890")
    {
        using var response = await client.PostAsJsonAsync("/api/users", new { fullName = "Sample Person", email, cpf });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        return (response.Headers.Location, await response.Content.ReadFromJsonAsync<JsonElement>());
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
