using System.Text.Json.Nodes;
using Domain.Enums;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Api.OpenApi;

// UserStatusJsonConverter and UserProfileJsonConverter serialize the enums as text, which the default
// schema generator cannot see.
internal sealed class UserStatusSchemaTransformer : IOpenApiSchemaTransformer
{
    public Task TransformAsync(OpenApiSchema schema, OpenApiSchemaTransformerContext context,
        CancellationToken cancellationToken)
    {
        if (context.JsonTypeInfo.Type == typeof(UserStatus))
        {
            AsTextEnum(schema, "active", "inactive");
        }

        if (context.JsonTypeInfo.Type == typeof(UserProfile))
        {
            AsTextEnum(schema, "master", "manager", "buyer", "seller");
        }

        return Task.CompletedTask;
    }

    private static void AsTextEnum(OpenApiSchema schema, params string[] values)
    {
        schema.Type = JsonSchemaType.String;
        schema.Format = null;
        schema.Pattern = null;
        schema.Enum = [.. values.Select(value => (JsonNode)JsonValue.Create(value))];
    }
}
