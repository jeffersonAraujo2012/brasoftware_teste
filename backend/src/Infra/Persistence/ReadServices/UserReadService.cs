using System.Linq.Expressions;
using Application.Time;
using Application.Users.DTOs;
using Application.Users.Interfaces;
using Application.Users.Queries.ListUsers;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Infra.Persistence.ReadServices;

internal sealed class UserReadService(UserManagementDbContext database, BusinessTimeZone timeZone) : IUserReadService
{
    // Projects each row straight into the DTO, so no User entity is built or tracked by EF Core.
    private static readonly Expression<Func<User, UserDto>> ToDto = user => new UserDto(
        user.Id,
        user.FullName,
        user.Email.Value,
        user.Cpf.Value,
        user.CreatedAt,
        user.Status,
        user.Profile,
        user.IdentityId);

    public Task<UserDto?> GetByIdAsync(long id, CancellationToken cancellationToken)
        => database.Users
            .Where(user => user.Id == id)
            .Select(ToDto)
            .SingleOrDefaultAsync(cancellationToken);

    public Task<(IReadOnlyList<UserDto> Items, int TotalItems)> ListAsync(
        UserFilter filter, int page, int pageSize, UserSortField sortField, SortDirection sortDirection,
        CancellationToken cancellationToken)
        => ReadPageAsync(Filtered(filter), users => sortField switch
        {
            UserSortField.FullName => SortOn(users, user => user.FullName, sortDirection),
            UserSortField.Email => SortOn(users, user => user.Email, sortDirection),
            UserSortField.Cpf => SortOn(users, user => user.Cpf, sortDirection),
            UserSortField.CreatedAt => SortOn(users, user => user.CreatedAt, sortDirection),
            UserSortField.Status => SortOn(users, user => user.Status, sortDirection),
            _ => throw new ArgumentOutOfRangeException(nameof(sortField))
        }, page, pageSize, cancellationToken);

    private IQueryable<User> Filtered(UserFilter filter)
    {
        var users = filter.Email is null ? database.Users : WithEmailContaining(filter.Email);

        if (filter.Name is not null)
        {
            var pattern = ContainsPattern(filter.Name);
            users = users.Where(user => EF.Functions.ILike(user.FullName, pattern, EscapeCharacter));
        }

        if (filter.Status is { } status)
        {
            users = users.Where(user => user.Status == status);
        }

        // Dates are whole days in the business time zone, turned into UTC, the zone of the stored dates.
        if (filter.CreatedFrom is { } from)
        {
            var start = timeZone.StartOfDayUtc(from);
            users = users.Where(user => user.CreatedAt >= start);
        }

        if (filter.CreatedTo is { } to)
        {
            var end = timeZone.StartOfDayUtc(to.AddDays(1));
            users = users.Where(user => user.CreatedAt < end);
        }

        return users;
    }

    // The e-mail column goes through a value converter, which LINQ cannot search by substring, so the e-mail
    // is matched in SQL, as a parameter. It must be the first step of the query, before any LINQ filter.
    private IQueryable<User> WithEmailContaining(string email)
    {
        var pattern = ContainsPattern(email);
        return database.Users.FromSql($@"SELECT * FROM users WHERE email ILIKE {pattern} ESCAPE '\'");
    }

    private const string EscapeCharacter = @"\";

    // ILIKE pattern for "contains", ignoring case. The wildcards typed by the person are matched literally.
    private static string ContainsPattern(string value)
        => $"%{value.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_")}%";

    // Counts the matching users, then reads one page. The ID breaks ties, so paging is deterministic.
    private static async Task<(IReadOnlyList<UserDto> Items, int TotalItems)> ReadPageAsync(
        IQueryable<User> users, Func<IQueryable<User>, IOrderedQueryable<User>> order,
        int page, int pageSize, CancellationToken cancellationToken)
    {
        var totalItems = await users.CountAsync(cancellationToken);
        var offset = ((long)page - 1) * pageSize;
        if (offset >= totalItems)
        {
            return ([], totalItems);
        }

        var items = await order(users).ThenBy(user => user.Id)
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
