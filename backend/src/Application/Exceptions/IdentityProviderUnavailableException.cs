namespace Application.Exceptions;

public sealed class IdentityProviderUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
