using FluentValidation;

namespace Application.Users.Queries.ListUsers;

// Also checks the filter returned by the AI, which the handler copies into the query: the AI is treated as
// untrusted input, like a user, and a filter that passes the JSON schema can still make no sense.
public sealed class ListUsersQueryValidator : AbstractValidator<ListUsersQuery>
{
    public ListUsersQueryValidator()
    {
        RuleLevelCascadeMode = CascadeMode.Stop;

        RuleFor(x => x.Page)
            .GreaterThanOrEqualTo(1);

        RuleFor(x => x.PageSize)
            .InclusiveBetween(1, ListUsersQuery.MaxPageSize);

        RuleFor(x => x.SortBy)
            .NotEmpty()
            .Must(sortBy => ListUsersQuery.SortFields.ContainsKey(sortBy!))
            .WithMessage("Sort field must be fullName, email, cpf, createdAt, or status.");

        RuleFor(x => x.SortDirection)
            .NotEmpty()
            .Must(direction => ListUsersQuery.SortDirections.ContainsKey(direction!))
            .WithMessage("Sort direction must be asc or desc.");

        RuleFor(x => x.AiText)
            .Must(text => text is null || text.Trim().Length <= ListUsersQuery.MaxAiTextLength)
            .WithMessage($"AI text must have at most {ListUsersQuery.MaxAiTextLength} characters.");

        RuleFor(x => x.Name)
            .Must(name => name is null || name.Trim().Length <= UserFilter.MaxNameLength)
            .WithMessage($"Name must have at most {UserFilter.MaxNameLength} characters.");

        RuleFor(x => x.Email)
            .Must(email => email is null || email.Trim().Length <= UserFilter.MaxEmailLength)
            .WithMessage($"E-mail must have at most {UserFilter.MaxEmailLength} characters.");

        RuleFor(x => x.Status)
            .Must(status => status is null || ListUsersQuery.Statuses.ContainsKey(status))
            .WithMessage("Status must be active or inactive.");

        RuleFor(x => x.CreatedTo)
            .GreaterThanOrEqualTo(x => x.CreatedFrom)
            .When(x => x.CreatedFrom is not null)
            .WithMessage("The end date must not be earlier than the start date.");
    }
}
