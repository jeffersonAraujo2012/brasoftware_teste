using Api.Requests;
using Api.Responses;
using Api.Security;
using Application.Users.Commands.CreateUser;
using Application.Users.Commands.DeleteUser;
using Application.Users.Commands.UpdateUser;
using Application.Users.Queries.GetUser;
using Application.Users.Queries.ListUsers;
using Domain.Enums;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Api.Controllers;

// Every route needs a valid access token from Keycloak (401 otherwise) and a profile allowed by its policy
// (403 otherwise). Rules that depend on the user being changed run before the command is sent.
[ApiController]
[Route("api/users")]
[Authorize(Policy = Policies.ReadUsers)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
[ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError)]
public sealed class UsersController(ISender sender, IAuthorizationService authorization) : ControllerBase
{
    // 503 means Keycloak is unavailable: the login account could not be created, so nothing was saved.
    [HttpPost]
    [Authorize(Policy = Policies.ManageUsers)]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<UserResponse>> Create(CreateUserRequest request, CancellationToken cancellationToken)
    {
        if (request.Profile is { } profile)
        {
            await EnsureCanManageAsync(profile);
        }

        var command = new CreateUserCommand(
            request.FullName,
            request.Email,
            request.Cpf,
            request.Status,
            request.Profile,
            request.TemporaryPassword);
        var user = await sender.Send(command, cancellationToken);
        return Created($"/api/users/{user.Id}", UserResponse.From(user));
    }

    // With aiText, the AI only turns the text into a filter; the users are read by the API,
    // and no user data is sent to it. 422 means the text could not be turned into a filter;
    // 503 means the AI is unavailable (no key, provider error, or timeout).
    [HttpGet]
    [ProducesResponseType(typeof(ListUsersResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<ListUsersResponse>> List(
        [FromQuery] ListUsersRequest request, CancellationToken cancellationToken)
    {
        var query = new ListUsersQuery(
            request.Page,
            request.PageSize,
            request.SortBy,
            request.SortDirection,
            request.AiText,
            request.Name,
            request.Email,
            request.Status,
            request.CreatedFrom,
            request.CreatedTo);
        var result = await sender.Send(query, cancellationToken);
        return Ok(ListUsersResponse.From(result));
    }

    [HttpGet("{id}")]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserResponse>> GetById(long id, CancellationToken cancellationToken)
    {
        var query = new GetUserQuery(id);
        var user = await sender.Send(query, cancellationToken);
        return Ok(UserResponse.From(user));
    }

    [HttpPut("{id}")]
    [Authorize(Policy = Policies.ManageUsers)]
    [ProducesResponseType(typeof(UserResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<ActionResult<UserResponse>> Update(
        long id, UpdateUserRequest request, CancellationToken cancellationToken)
    {
        // Both the current profile and the new one count: a manager can neither edit a master
        // nor turn someone into one.
        var current = await sender.Send(new GetUserQuery(id), cancellationToken);
        await EnsureCanManageAsync(current.Profile);
        if (request.Profile is { } profile)
        {
            await EnsureCanManageAsync(profile);
        }

        var command = new UpdateUserCommand(
            id,
            request.FullName,
            request.Email,
            request.Cpf,
            request.Status,
            request.Profile);
        var user = await sender.Send(command, cancellationToken);
        return Ok(UserResponse.From(user));
    }

    [HttpDelete("{id}")]
    [Authorize(Policy = Policies.DeleteUsers)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Delete(long id, CancellationToken cancellationToken)
    {
        var user = await sender.Send(new GetUserQuery(id), cancellationToken);
        var result = await authorization.AuthorizeAsync(User, user, new DeleteUserRequirement());
        if (!result.Succeeded)
        {
            throw new ForbiddenOperationException("You cannot delete your own account.");
        }

        var command = new DeleteUserCommand(id);
        await sender.Send(command, cancellationToken);
        return NoContent();
    }

    private async Task EnsureCanManageAsync(UserProfile profile)
    {
        var result = await authorization.AuthorizeAsync(User, profile, new ManageProfileRequirement());
        if (!result.Succeeded)
        {
            throw new ForbiddenOperationException("Only a master can create, edit, or delete master users.");
        }
    }
}
