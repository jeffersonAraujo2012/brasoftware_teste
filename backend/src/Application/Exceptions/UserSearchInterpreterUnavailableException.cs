namespace Application.Exceptions;

public sealed class UserSearchInterpreterUnavailableException(string message, Exception? innerException = null)
    : Exception(message, innerException);
