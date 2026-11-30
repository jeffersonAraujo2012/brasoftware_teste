using Microsoft.Extensions.Configuration;

namespace Infra.Ai;

// Read from the "OpenAI" section. The API key never goes into appsettings: it comes from user-secrets
// in development and from an environment variable (OpenAI__ApiKey) in containers.
internal sealed record OpenAiSettings(string? ApiKey, string Model, TimeSpan Timeout)
{
    internal const string SectionName = "OpenAI";
    internal const string DefaultModel = "gpt-4o-mini";
    internal const int DefaultTimeoutSeconds = 10;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey);

    public static OpenAiSettings From(IConfiguration configuration)
    {
        var section = configuration.GetSection(SectionName);
        var model = section["Model"];
        var timeoutSeconds = int.TryParse(section["TimeoutSeconds"], out var seconds) && seconds > 0
            ? seconds
            : DefaultTimeoutSeconds;

        return new OpenAiSettings(
            section["ApiKey"],
            string.IsNullOrWhiteSpace(model) ? DefaultModel : model,
            TimeSpan.FromSeconds(timeoutSeconds));
    }
}
