using Application.Users.Queries.ListUsers;
using FluentValidation;
using FluentValidation.Results;

namespace Application.Tests.Users.Queries.ListUsers;

public sealed class ListUsersQueryValidatorTests
{
    private const string SortByError = "Sort field must be fullName, email, cpf, createdAt, or status.";
    private const string SortDirectionError = "Sort direction must be asc or desc.";

    private static readonly ListUsersQuery Valid = new();

    private readonly ListUsersQueryValidator _validator = new();

    [Fact]
    public void StopsAtNotEmptyWhenEmptySortByWouldAlsoFailTheSupportedFieldRule()
    {
        var query = Valid with { SortBy = "" };
        var validatorThatContinues = new ListUsersQueryValidator { RuleLevelCascadeMode = CascadeMode.Continue };

        var resultIfContinuing = validatorThatContinues.Validate(query);
        var result = _validator.Validate(query);

        Assert.Equal(
            ["NotEmptyValidator", "PredicateValidator"],
            resultIfContinuing.Errors.Select(error => error.ErrorCode));
        AssertSingleError(result, "SortBy", "NotEmptyValidator");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MinValue)]
    public void RejectsPageBelowOne(int page)
    {
        var result = _validator.Validate(Valid with { Page = page });

        AssertSingleError(result, "Page", "GreaterThanOrEqualValidator");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void AcceptsPageFromOne(int page)
    {
        var result = _validator.Validate(Valid with { Page = page });

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(ListUsersQuery.MaxPageSize + 1)]
    public void RejectsPageSizeOutsideRange(int pageSize)
    {
        var result = _validator.Validate(Valid with { PageSize = pageSize });

        AssertSingleError(result, "PageSize", "InclusiveBetweenValidator");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(ListUsersQuery.MaxPageSize)]
    public void AcceptsPageSizeAtRangeLimits(int pageSize)
    {
        var result = _validator.Validate(Valid with { PageSize = pageSize });

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectsMissingSortBy(string? sortBy)
    {
        var result = _validator.Validate(Valid with { SortBy = sortBy });

        AssertSingleError(result, "SortBy", "NotEmptyValidator");
    }

    [Theory]
    [InlineData("id")]
    [InlineData("FullName")]
    [InlineData("created_at")]
    public void RejectsUnsupportedOrDifferentlyCasedSortBy(string sortBy)
    {
        var result = _validator.Validate(Valid with { SortBy = sortBy });

        AssertSingleError(result, "SortBy", "PredicateValidator", SortByError);
    }

    [Theory]
    [InlineData("fullName")]
    [InlineData("email")]
    [InlineData("cpf")]
    [InlineData("createdAt")]
    [InlineData("status")]
    public void AcceptsEverySupportedSortBy(string sortBy)
    {
        var result = _validator.Validate(Valid with { SortBy = sortBy });

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectsMissingSortDirection(string? sortDirection)
    {
        var result = _validator.Validate(Valid with { SortDirection = sortDirection });

        AssertSingleError(result, "SortDirection", "NotEmptyValidator");
    }

    [Theory]
    [InlineData("up")]
    [InlineData("ASC")]
    [InlineData("descending")]
    public void RejectsUnsupportedOrDifferentlyCasedSortDirection(string sortDirection)
    {
        var result = _validator.Validate(Valid with { SortDirection = sortDirection });

        AssertSingleError(result, "SortDirection", "PredicateValidator", SortDirectionError);
    }

    [Theory]
    [InlineData("asc")]
    [InlineData("desc")]
    public void AcceptsEverySupportedSortDirection(string sortDirection)
    {
        var result = _validator.Validate(Valid with { SortDirection = sortDirection });

        Assert.True(result.IsValid);
    }

    [Fact]
    public void AcceptsDefaultQuery()
    {
        var result = _validator.Validate(new ListUsersQuery());

        Assert.True(result.IsValid);
    }

    private static void AssertSingleError(
        ValidationResult result, string property, string errorCode, string? message = null)
    {
        var error = Assert.Single(result.Errors);
        Assert.Equal(property, error.PropertyName);
        Assert.Equal(errorCode, error.ErrorCode);
        if (message is not null)
        {
            Assert.Equal(message, error.ErrorMessage);
        }
    }
}
