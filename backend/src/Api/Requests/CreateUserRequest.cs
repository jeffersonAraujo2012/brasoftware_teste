using Domain.Enums;

namespace Api.Requests;

public sealed class CreateUserRequest
{
    public string? FullName { get; init; }
    public string? Email { get; init; }
    public string? Cpf { get; init; }
    public UserStatus? Status { get; init; } = UserStatus.Active;
    public UserProfile? Profile { get; init; }

    // Sent to Keycloak only; the person chooses a new password on the first login.
    public string? TemporaryPassword { get; init; }
}
