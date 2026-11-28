using Application.Users.Commands.DeleteUser;

namespace Application.Tests.Users.Commands.DeleteUser;

public sealed class DeleteUserCommandValidatorTests
{
    private readonly DeleteUserCommandValidator _validator = new();

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(long.MinValue)]
    public void RejectsIdThatIsNotPositive(long id)
    {
        var result = _validator.Validate(new DeleteUserCommand(id));

        var error = Assert.Single(result.Errors);
        Assert.Equal("Id", error.PropertyName);
        Assert.Equal("GreaterThanValidator", error.ErrorCode);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(long.MaxValue)]
    public void AcceptsPositiveId(long id)
    {
        var result = _validator.Validate(new DeleteUserCommand(id));

        Assert.True(result.IsValid);
    }
}
