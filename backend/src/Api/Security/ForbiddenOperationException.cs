namespace Api.Security;

// The role allows the route, but not this user: the message says why, for the interface to show.
internal sealed class ForbiddenOperationException(string message) : Exception(message);
