using Application.Users.DTOs;
using Domain.Enums;

namespace Api.Responses;

public sealed record UserResponse(
    long Id,
    string FullName,
    string Email,
    string Cpf,
    DateTime CreatedAt,
    UserStatus Status,
    UserProfile Profile)
{
    internal static UserResponse From(UserDto user)
        => new(user.Id, user.FullName, user.Email, user.Cpf, user.CreatedAt, user.Status, user.Profile);
}
