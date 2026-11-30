using System.Globalization;
using System.Text.Json;
using Application.Exceptions;
using Application.Users.Queries.ListUsers;
using Domain.Enums;

namespace Infra.Ai;

// Reads the model's answer. The schema should guarantee the format, but the answer still comes from outside,
// so anything unexpected is reported as an unavailable interpreter instead of being trusted.
internal static class UserSearchResponse
{
    public static UserSearchInterpretation Parse(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;

            if (!root.GetProperty("understood").GetBoolean())
            {
                return UserSearchInterpretation.Unsupported(ReadString(root, "unsupportedReason"));
            }

            return UserSearchInterpretation.Understood(new UserFilter(
                ReadString(root, "name"),
                ReadString(root, "email"),
                ReadStatus(root),
                ReadDate(root, "createdFrom"),
                ReadDate(root, "createdTo")));
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException
                                              or KeyNotFoundException or FormatException)
        {
            throw new UserSearchInterpreterUnavailableException(
                "The AI answered outside the expected format.", exception);
        }
    }

    private static string? ReadString(JsonElement root, string name)
    {
        var value = root.GetProperty(name).GetString();
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static UserStatus? ReadStatus(JsonElement root) => ReadString(root, "status") switch
    {
        null => null,
        "active" => UserStatus.Active,
        "inactive" => UserStatus.Inactive,
        var other => throw new FormatException($"Unknown status '{other}'.")
    };

    private static DateOnly? ReadDate(JsonElement root, string name)
        => ReadString(root, name) is { } value
            ? DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture)
            : null;
}
