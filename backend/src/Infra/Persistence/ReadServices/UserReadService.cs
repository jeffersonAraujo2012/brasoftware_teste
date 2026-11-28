using System.Linq.Expressions;
using Application.Users.DTOs;
using Application.Users.Interfaces;
using Application.Users.Queries.ListUsers;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infra.Persistence.ReadServices;

internal sealed class UserReadService(UserManagementDbContext database) : IUserReadService
{
    // Projects each row straight into the DTO, so no User entity is built or tracked by EF Core.
    private static readonly Expression<Func<User, UserDto>> ToDto = user => new UserDto(
        user.Id,
        user.FullName,
        user.Email.Value,
        user.Cpf.Value,
        user.CreatedAt,
        user.Status);

    public Task<UserDto?> GetByIdAsync(long id, CancellationToken cancellationToken)
        => database.Users
            .Where(user => user.Id == id)
            .Select(ToDto)
            .SingleOrDefaultAsync(cancellationToken);

    public async Task<(IReadOnlyList<UserDto> Items, int TotalItems)> ListAsync(
        int page, int pageSize, UserSortField sortField, SortDirection sortDirection, CancellationToken cancellationToken)
    {
        var users = database.Users.AsQueryable();
        var totalItems = await users.CountAsync(cancellationToken);
        var offset = ((long)page - 1) * pageSize;
        if (offset >= totalItems)
        {
            return ([], totalItems);
        }

        var ordered = sortField switch
        {
            UserSortField.FullName => SortOn(users, user => user.FullName, sortDirection),
            UserSortField.Email => SortOn(users, user => user.Email, sortDirection),
            UserSortField.Cpf => SortOn(users, user => user.Cpf, sortDirection),
            UserSortField.CreatedAt => SortOn(users, user => user.CreatedAt, sortDirection),
            UserSortField.Status => SortOn(users, user => user.Status, sortDirection),
            _ => throw new ArgumentOutOfRangeException(nameof(sortField))
        };

        var items = await ordered.ThenBy(user => user.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .Select(ToDto)
            .ToListAsync(cancellationToken);
        return (items, totalItems);
    }

    private static IOrderedQueryable<User> SortOn<TKey>(
        IQueryable<User> users, Expression<Func<User, TKey>> key, SortDirection direction)
        => direction == SortDirection.Asc ? users.OrderBy(key) : users.OrderByDescending(key);
}
