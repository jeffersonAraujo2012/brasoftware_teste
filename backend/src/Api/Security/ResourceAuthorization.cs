using Application.Users.DTOs;
using Domain.Enums;
using Microsoft.AspNetCore.Authorization;

namespace Api.Security;

// Rules that depend on the user being changed, not only on the role of who is asking (resource-based
// authorization): roles alone cannot say "a manager edits sellers but not masters".

internal sealed class ManageProfileRequirement : IAuthorizationRequirement;

// The resource is the profile of the user being created or edited, before and after the change.
internal sealed class ManageProfileHandler : AuthorizationHandler<ManageProfileRequirement, UserProfile>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, ManageProfileRequirement requirement, UserProfile profile)
    {
        if (context.User.IsInRole(Roles.Master)
            || (context.User.IsInRole(Roles.Manager) && profile != UserProfile.Master))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

internal sealed class DeleteUserRequirement : IAuthorizationRequirement;

// Deleting your own account would leave the system without the person who manages it.
internal sealed class DeleteUserHandler : AuthorizationHandler<DeleteUserRequirement, UserDto>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context, DeleteUserRequirement requirement, UserDto user)
    {
        var ownAccount = user.IdentityId is { } identityId
                         && context.User.FindFirst("sub")?.Value == identityId.ToString();
        if (context.User.IsInRole(Roles.Master) && !ownAccount)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
