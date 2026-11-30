using Application.Users.DTOs;
using Domain.Enums;
using MediatR;

namespace Application.Users.Commands.CreateUser;

// TemporaryPassword goes only to the identity provider, which asks for a new one on the first login.
public sealed record CreateUserCommand(
    string? FullName,
    string? Email,
    string? Cpf,
    UserStatus? Status,
    UserProfile? Profile,
    string? TemporaryPassword) : IRequest<UserDto>
{
    public const int MinPasswordLength = 8;
    public const int MaxPasswordLength = 128;
}
