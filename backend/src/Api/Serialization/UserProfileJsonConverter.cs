using System.Text.Json;
using System.Text.Json.Serialization;
using Domain.Enums;

namespace Api.Serialization;

// Accepts only the exact contract values, like UserStatusJsonConverter.
internal sealed class UserProfileJsonConverter : JsonConverter<UserProfile>
{
    internal static readonly IReadOnlyDictionary<UserProfile, string> Values = new Dictionary<UserProfile, string>
    {
        [UserProfile.Master] = "master",
        [UserProfile.Manager] = "manager",
        [UserProfile.Buyer] = "buyer",
        [UserProfile.Seller] = "seller"
    };

    public override UserProfile Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String)
        {
            foreach (var (profile, value) in Values)
            {
                if (reader.ValueTextEquals(value))
                {
                    return profile;
                }
            }
        }

        throw new InvalidContractValueException("Profile must be master, manager, buyer, or seller.");
    }

    public override void Write(Utf8JsonWriter writer, UserProfile value, JsonSerializerOptions options)
        => writer.WriteStringValue(Values.TryGetValue(value, out var text) ? text : throw new JsonException("Profile is invalid."));
}
