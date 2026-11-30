using Domain.Entities;
using Domain.Enums;

namespace Application.Users.DTOs;

// IdentityId stays inside the server: the API uses it for authorization (no one deletes their own account)
// but never returns it.
public sealed record UserDto(
    long Id,
    string FullName,
    string Email,
    string Cpf,
    DateTime CreatedAt,
    UserStatus Status,
    UserProfile Profile,
    Guid? IdentityId)
{
    public static UserDto FromEntity(User user)
        => new(user.Id, user.FullName, user.Email.Value, user.Cpf.Value, user.CreatedAt, user.Status,
            user.Profile, user.IdentityId);
}
