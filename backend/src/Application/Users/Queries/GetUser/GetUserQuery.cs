using Application.Users.DTOs;
using MediatR;

namespace Application.Users.Queries.GetUser;

public sealed record GetUserQuery(long Id) : IRequest<UserDto>;
