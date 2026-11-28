using Application.Users.Queries.GetUser;

namespace Application.Tests.Users.Queries.GetUser;

public sealed class GetUserQueryValidatorTests
{
    private readonly GetUserQueryValidator _validator = new();

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(long.MinValue)]
    public void RejectsIdThatIsNotPositive(long id)
    {
        var result = _validator.Validate(new GetUserQuery(id));

        var error = Assert.Single(result.Errors);
        Assert.Equal("Id", error.PropertyName);
        Assert.Equal("GreaterThanValidator", error.ErrorCode);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(long.MaxValue)]
    public void AcceptsPositiveId(long id)
    {
        var result = _validator.Validate(new GetUserQuery(id));

        Assert.True(result.IsValid);
    }
}
