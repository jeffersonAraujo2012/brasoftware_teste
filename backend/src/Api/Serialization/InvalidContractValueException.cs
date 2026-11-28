using System.Text.Json;

namespace Api.Serialization;

// Thrown only by this API's own JSON converters when a value breaks the public contract. Its message is written
// for clients and is returned as is. Any other JsonException, including those from future or third-party
// converters, keeps a generic message, because serializer messages can expose type names and byte positions.
// The type is sealed and internal so that code outside this assembly cannot raise or extend it.
internal sealed class InvalidContractValueException(string message) : JsonException(message);
