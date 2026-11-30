using Application.Users.Queries.ListUsers;

namespace Application.Users.DTOs;

// The applied filter comes back with the page, so the interface can show what the AI understood.
public sealed record UserListDto(UserFilter Filter, UserPageDto Page);
