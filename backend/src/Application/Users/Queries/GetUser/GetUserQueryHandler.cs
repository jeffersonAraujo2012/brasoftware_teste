using Application.Exceptions;
using Application.Users.DTOs;
using Application.Users.Interfaces;
using MediatR;

namespace Application.Users.Queries.GetUser;

internal sealed class GetUserQueryHandler(IUserReadService readService) : IRequestHandler<GetUserQuery, UserDto>
{
    public async Task<UserDto> Handle(GetUserQuery request, CancellationToken cancellationToken)
        => await readService.GetByIdAsync(request.Id, cancellationToken)
            ?? throw new UserNotFoundException(request.Id);
}
