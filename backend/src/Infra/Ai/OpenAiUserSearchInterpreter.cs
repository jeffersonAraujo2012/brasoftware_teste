using System.ClientModel;
using Application.Exceptions;
using Application.Users.Interfaces;
using Application.Users.Queries.ListUsers;
using Microsoft.Extensions.Logging;
using OpenAI.Chat;

namespace Infra.Ai;

// Asks an OpenAI model to turn the question into a filter, using structured outputs: the model must answer
// with JSON that follows UserSearchPrompt.Schema. Only the question and today's date are sent.
internal sealed class OpenAiUserSearchInterpreter(ChatClient client, ILogger<OpenAiUserSearchInterpreter> logger)
    : IUserSearchInterpreter
{
    // Enough for the filter; a longer answer means the model went off track.
    private const int MaxOutputTokens = 200;

    public async Task<UserSearchInterpretation> InterpretAsync(
        string text, DateOnly today, CancellationToken cancellationToken)
    {
        ChatMessage[] messages = [new SystemChatMessage(UserSearchPrompt.Instructions(today)), new UserChatMessage(text)];
        // The SDK writes into the options on each call, so they are not shared between requests.
        var options = new ChatCompletionOptions
        {
            Temperature = 0,
            MaxOutputTokenCount = MaxOutputTokens,
            ResponseFormat = ChatResponseFormat.CreateJsonSchemaFormat(
                UserSearchPrompt.SchemaName, BinaryData.FromString(UserSearchPrompt.Schema), jsonSchemaIsStrict: true)
        };

        ChatCompletion completion;
        try
        {
            completion = (await client.CompleteChatAsync(messages, options, cancellationToken)).Value;
        }
        catch (Exception exception) when (IsProviderFailure(exception, cancellationToken))
        {
            throw new UserSearchInterpreterUnavailableException("The AI provider did not answer.", exception);
        }

        logger.LogInformation(
            "User search interpreted by {Model}: {InputTokens} input tokens, {OutputTokens} output tokens, finish {FinishReason}.",
            completion.Model, completion.Usage?.InputTokenCount, completion.Usage?.OutputTokenCount,
            completion.FinishReason);

        // The model declined to answer, for instance for safety reasons.
        if (!string.IsNullOrWhiteSpace(completion.Refusal))
        {
            return UserSearchInterpretation.Unsupported(completion.Refusal);
        }

        if (completion.FinishReason != ChatFinishReason.Stop || completion.Content.Count == 0)
        {
            throw new UserSearchInterpreterUnavailableException(
                $"The AI answer was incomplete (finish reason {completion.FinishReason}).");
        }

        return UserSearchResponse.Parse(completion.Content[0].Text);
    }

    // A cancellation requested by the caller is not a provider failure: it must reach the caller as is.
    private static bool IsProviderFailure(Exception exception, CancellationToken cancellationToken)
        => exception is ClientResultException or HttpRequestException or TimeoutException
           || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested);
}
