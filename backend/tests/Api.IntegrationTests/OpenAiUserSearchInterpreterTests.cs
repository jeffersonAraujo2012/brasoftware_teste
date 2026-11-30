using System.ClientModel;
using System.ClientModel.Primitives;
using System.Net;
using System.Text;
using System.Text.Json;
using Application.Exceptions;
using Application.Users.Queries.ListUsers;
using Domain.Enums;
using Infra.Ai;
using Microsoft.Extensions.Logging.Abstractions;
using OpenAI;
using OpenAI.Chat;

namespace Api.IntegrationTests;

// Runs the real OpenAI adapter against a fake HTTP server: checks what leaves the application
// and how each kind of answer, expected or not, is handled. No request reaches OpenAI.
public sealed class OpenAiUserSearchInterpreterTests
{
    private const string Question = "inactive users created in October";
    private static readonly DateOnly Today = new(2026, 11, 30);

    private const string FilterAnswer = """
        {"understood":true,"name":"souza","email":"@store.test","status":"inactive","createdFrom":"2026-10-01","createdTo":"2026-10-31","unsupportedReason":null}
        """;

    // REVIEW: Request: only the instructions with today's date and the question, with a strict JSON schema.

    [Fact]
    public async Task SendsOnlyTheInstructionsAndTheQuestion()
    {
        var server = new FakeOpenAi(_ => Completion(FilterAnswer));

        await Interpreter(server).InterpretAsync(Question, Today, CancellationToken.None);

        using var body = JsonDocument.Parse(server.LastBody!);
        var messages = body.RootElement.GetProperty("messages").EnumerateArray().ToArray();
        Assert.Equal(2, messages.Length);
        Assert.Equal("system", messages[0].GetProperty("role").GetString());
        Assert.Contains("Today is 2026-11-30.", messages[0].GetProperty("content").GetString());
        Assert.Equal("user", messages[1].GetProperty("role").GetString());
        Assert.Equal(Question, messages[1].GetProperty("content").GetString());
    }

    [Fact]
    public async Task AsksForTheStrictSchemaWithTheConfiguredModel()
    {
        var server = new FakeOpenAi(_ => Completion(FilterAnswer));

        await Interpreter(server).InterpretAsync(Question, Today, CancellationToken.None);

        using var body = JsonDocument.Parse(server.LastBody!);
        var root = body.RootElement;
        Assert.Equal("gpt-4o-mini", root.GetProperty("model").GetString());
        Assert.Equal(0, root.GetProperty("temperature").GetDouble());
        var format = root.GetProperty("response_format");
        Assert.Equal("json_schema", format.GetProperty("type").GetString());
        Assert.Equal(UserSearchPrompt.SchemaName, format.GetProperty("json_schema").GetProperty("name").GetString());
        Assert.True(format.GetProperty("json_schema").GetProperty("strict").GetBoolean());
        Assert.Equal("Bearer test-key", server.LastAuthorization);
    }

    // REVIEW: Answer: a filter, an unsupported request, or a refusal.

    [Fact]
    public async Task ReturnsTheFilterFromTheAnswer()
    {
        var server = new FakeOpenAi(_ => Completion(FilterAnswer));

        var interpretation = await Interpreter(server).InterpretAsync(Question, Today, CancellationToken.None);

        var filter = Assert.IsType<UserFilter>(interpretation.Filter);
        Assert.Equal("souza", filter.Name);
        Assert.Equal("@store.test", filter.Email);
        Assert.Equal(UserStatus.Inactive, filter.Status);
        Assert.Equal(new DateOnly(2026, 10, 1), filter.CreatedFrom);
        Assert.Equal(new DateOnly(2026, 10, 31), filter.CreatedTo);
    }

    [Fact]
    public async Task TreatsBlankTextFieldsAsMissing()
    {
        var server = new FakeOpenAi(_ => Completion("""
            {"understood":true,"name":null,"email":"  ","status":null,"createdFrom":null,"createdTo":null,"unsupportedReason":null}
            """));

        var interpretation = await Interpreter(server).InterpretAsync("all users", Today, CancellationToken.None);

        Assert.NotNull(interpretation.Filter);
        Assert.Null(interpretation.Filter.Email);
    }

    [Fact]
    public async Task ReturnsUnsupportedWithTheReasonFromTheAnswer()
    {
        var server = new FakeOpenAi(_ => Completion("""
            {"understood":false,"name":null,"email":null,"status":null,"createdFrom":null,"createdTo":null,"unsupportedReason":"Esta busca só lê dados."}
            """));

        var interpretation = await Interpreter(server).InterpretAsync("delete them", Today, CancellationToken.None);

        Assert.Null(interpretation.Filter);
        Assert.Equal("Esta busca só lê dados.", interpretation.UnsupportedReason);
    }

    [Fact]
    public async Task ReturnsUnsupportedWhenTheModelRefuses()
    {
        var server = new FakeOpenAi(_ => Completion(content: null, refusal: "I can't help with that."));

        var interpretation = await Interpreter(server).InterpretAsync(Question, Today, CancellationToken.None);

        Assert.Null(interpretation.Filter);
        Assert.Equal("I can't help with that.", interpretation.UnsupportedReason);
    }

    // REVIEW: Failures: provider errors, timeouts and answers outside the format -> UserSearchInterpreterUnavailableException.

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    public async Task ProviderErrorMeansUnavailable(HttpStatusCode status)
    {
        var server = new FakeOpenAi(_ => new HttpResponseMessage(status)
        {
            Content = new StringContent("""{"error":{"message":"failure"}}""", Encoding.UTF8, "application/json")
        });

        await Assert.ThrowsAsync<UserSearchInterpreterUnavailableException>(
            () => Interpreter(server).InterpretAsync(Question, Today, CancellationToken.None));
    }

    [Fact]
    public async Task SlowProviderMeansUnavailable()
    {
        var server = new FakeOpenAi(_ => Completion(FilterAnswer), delay: TimeSpan.FromSeconds(5));

        await Assert.ThrowsAsync<UserSearchInterpreterUnavailableException>(
            () => Interpreter(server, TimeSpan.FromMilliseconds(200)).InterpretAsync(Question, Today, CancellationToken.None));
    }

    [Fact]
    public async Task TruncatedAnswerMeansUnavailable()
    {
        var server = new FakeOpenAi(_ => Completion("""{"understood":tr""", finishReason: "length"));

        await Assert.ThrowsAsync<UserSearchInterpreterUnavailableException>(
            () => Interpreter(server).InterpretAsync(Question, Today, CancellationToken.None));
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("""{"understood":true}""")]
    [InlineData("""{"understood":"yes","name":null,"email":null,"status":null,"createdFrom":null,"createdTo":null,"unsupportedReason":null}""")]
    [InlineData("""{"understood":true,"name":null,"email":null,"status":"deleted","createdFrom":null,"createdTo":null,"unsupportedReason":null}""")]
    [InlineData("""{"understood":true,"name":null,"email":null,"status":null,"createdFrom":"31/10/2026","createdTo":null,"unsupportedReason":null}""")]
    public async Task AnswerOutsideTheFormatMeansUnavailable(string answer)
    {
        var server = new FakeOpenAi(_ => Completion(answer));

        await Assert.ThrowsAsync<UserSearchInterpreterUnavailableException>(
            () => Interpreter(server).InterpretAsync(Question, Today, CancellationToken.None));
    }

    [Fact]
    public async Task CallerCancellationIsNotTreatedAsAProviderFailure()
    {
        var server = new FakeOpenAi(_ => Completion(FilterAnswer), delay: TimeSpan.FromSeconds(5));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Interpreter(server).InterpretAsync(Question, Today, cancellation.Token));
    }

    private static OpenAiUserSearchInterpreter Interpreter(FakeOpenAi server, TimeSpan? timeout = null)
    {
        var options = new OpenAIClientOptions
        {
            Endpoint = new Uri("https://openai.test/v1"),
            Transport = new HttpClientPipelineTransport(new HttpClient(server)),
            RetryPolicy = new ClientRetryPolicy(maxRetries: 0),
            NetworkTimeout = timeout ?? TimeSpan.FromSeconds(10)
        };
        var client = new ChatClient("gpt-4o-mini", new ApiKeyCredential("test-key"), options);
        return new OpenAiUserSearchInterpreter(client, NullLogger<OpenAiUserSearchInterpreter>.Instance);
    }

    private static HttpResponseMessage Completion(string? content, string? refusal = null, string finishReason = "stop")
    {
        var completion = new
        {
            id = "chatcmpl-test",
            @object = "chat.completion",
            created = 1_780_000_000,
            model = "gpt-4o-mini",
            choices = new[]
            {
                new
                {
                    index = 0,
                    message = new { role = "assistant", content, refusal },
                    finish_reason = finishReason
                }
            },
            usage = new { prompt_tokens = 300, completion_tokens = 40, total_tokens = 340 }
        };
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(JsonSerializer.Serialize(completion), Encoding.UTF8, "application/json")
        };
    }

    private sealed class FakeOpenAi(Func<HttpRequestMessage, HttpResponseMessage> respond, TimeSpan? delay = null)
        : HttpMessageHandler
    {
        public string? LastBody { get; private set; }

        public string? LastAuthorization { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastAuthorization = request.Headers.Authorization?.ToString();
            LastBody = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            if (delay is { } wait)
            {
                await Task.Delay(wait, cancellationToken);
            }

            return respond(request);
        }
    }
}
