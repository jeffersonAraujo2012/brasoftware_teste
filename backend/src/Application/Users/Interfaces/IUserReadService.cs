using Application.Users.DTOs;
using Application.Users.Queries.ListUsers;

namespace Application.Users.Interfaces;

public interface IUserReadService
{
    Task<UserDto?> GetByIdAsync(long id, CancellationToken cancellationToken);
    Task<(IReadOnlyList<UserDto> Items, int TotalItems)> ListAsync(
        UserFilter filter, int page, int pageSize, UserSortField sortField, SortDirection sortDirection,
        CancellationToken cancellationToken);
}
