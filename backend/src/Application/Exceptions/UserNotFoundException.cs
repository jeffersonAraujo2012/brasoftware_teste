namespace Application.Exceptions;

public sealed class UserNotFoundException(long id, Exception? innerException = null)
    : Exception("User was not found.", innerException)
{
    public long Id { get; } = id;
}
