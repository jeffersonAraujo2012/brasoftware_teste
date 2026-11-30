using Application.Users.DTOs;
using Domain.Enums;
using MediatR;

namespace Application.Users.Commands.UpdateUser;

public sealed record UpdateUserCommand(
    long Id,
    string? FullName,
    string? Email,
    string? Cpf,
    UserStatus? Status,
    UserProfile? Profile) : IRequest<UserDto>;
