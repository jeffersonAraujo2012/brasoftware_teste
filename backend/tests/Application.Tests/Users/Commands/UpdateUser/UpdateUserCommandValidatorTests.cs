using Application.Users.Commands.UpdateUser;
using Domain.Entities;
using Domain.Enums;
using FluentValidation;
using FluentValidation.Results;

namespace Application.Tests.Users.Commands.UpdateUser;

public sealed class UpdateUserCommandValidatorTests
{
    private const string FullNameError = "Full name must be at most 150 characters.";
    private const string EmailError = "Email must be a valid address with at most 254 characters.";
    private const string CpfError = "CPF must be valid.";

    private static readonly UpdateUserCommand Valid =
        new(1, "Sample Person", "person@example.test", "012.345.678-90", UserStatus.Inactive, UserProfile.Buyer);

    private readonly UpdateUserCommandValidator _validator = new();

    [Fact]
    public void StopsAtNotEmptyWhenEmptyEmailWouldAlsoFailTheFormatRule()
    {
        var command = Valid with { Email = "" };
        var validatorThatContinues = new UpdateUserCommandValidator { RuleLevelCascadeMode = CascadeMode.Continue };

        var resultIfContinuing = validatorThatContinues.Validate(command);
        var result = _validator.Validate(command);

        Assert.Equal(
            ["NotEmptyValidator", "PredicateValidator"],
            resultIfContinuing.Errors.Select(error => error.ErrorCode));
        AssertSingleError(result, "Email", "NotEmptyValidator");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(long.MinValue)]
    public void RejectsIdThatIsNotPositive(long id)
    {
        var result = _validator.Validate(Valid with { Id = id });

        AssertSingleError(result, "Id", "GreaterThanValidator");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(long.MaxValue)]
    public void AcceptsPositiveId(long id)
    {
        var result = _validator.Validate(Valid with { Id = id });

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectsMissingFullName(string? fullName)
    {
        var result = _validator.Validate(Valid with { FullName = fullName });

        AssertSingleError(result, "FullName", "NotEmptyValidator");
    }

    [Fact]
    public void RejectsFullNameLongerThanMaximum()
    {
        var result = _validator.Validate(Valid with { FullName = new string('x', User.MaxFullNameLength + 1) });

        AssertSingleError(result, "FullName", "PredicateValidator", FullNameError);
    }

    [Fact]
    public void AcceptsFullNameAtMaximumLength()
    {
        var result = _validator.Validate(Valid with { FullName = new string('x', User.MaxFullNameLength) });

        Assert.True(result.IsValid);
    }

    [Fact]
    public void MeasuresFullNameLengthAfterTrimming()
    {
        var result = _validator.Validate(Valid with { FullName = $"  {new string('x', User.MaxFullNameLength)}  " });

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectsMissingEmail(string? email)
    {
        var result = _validator.Validate(Valid with { Email = email });

        AssertSingleError(result, "Email", "NotEmptyValidator");
    }

    [Fact]
    public void RejectsMalformedEmail()
    {
        var result = _validator.Validate(Valid with { Email = "no-at-sign" });

        AssertSingleError(result, "Email", "PredicateValidator", EmailError);
    }

    [Fact]
    public void RejectsEmailLongerThanMaximum()
    {
        var email = $"{new string('a', 70)}@{new string('b', 180)}.test";

        var result = _validator.Validate(Valid with { Email = email });

        AssertSingleError(result, "Email", "PredicateValidator", EmailError);
    }

    [Fact]
    public void AcceptsEmailWithSurroundingSpacesAndUppercase()
    {
        var result = _validator.Validate(Valid with { Email = " PERSON@EXAMPLE.TEST " });

        Assert.True(result.IsValid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void RejectsMissingCpf(string? cpf)
    {
        var result = _validator.Validate(Valid with { Cpf = cpf });

        AssertSingleError(result, "Cpf", "NotEmptyValidator");
    }

    [Theory]
    [InlineData("012.345.678-91")]
    [InlineData("111.111.111-11")]
    [InlineData("0123456789")]
    public void RejectsInvalidCpf(string cpf)
    {
        var result = _validator.Validate(Valid with { Cpf = cpf });

        AssertSingleError(result, "Cpf", "PredicateValidator", CpfError);
    }

    [Theory]
    [InlineData("012.345.678-90")]
    [InlineData("01234567890")]
    public void AcceptsCpfWithOrWithoutMask(string cpf)
    {
        var result = _validator.Validate(Valid with { Cpf = cpf });

        Assert.True(result.IsValid);
    }

    [Fact]
    public void RejectsMissingStatus()
    {
        var result = _validator.Validate(Valid with { Status = null });

        AssertSingleError(result, "Status", "NotNullValidator");
    }

    [Fact]
    public void RejectsUndefinedStatus()
    {
        var result = _validator.Validate(Valid with { Status = (UserStatus)42 });

        AssertSingleError(result, "Status", "EnumValidator");
    }

    [Theory]
    [InlineData(UserStatus.Active)]
    [InlineData(UserStatus.Inactive)]
    public void AcceptsEveryDefinedStatus(UserStatus status)
    {
        var result = _validator.Validate(Valid with { Status = status });

        Assert.True(result.IsValid);
    }

    [Fact]
    public void RejectsMissingProfile()
    {
        var result = _validator.Validate(Valid with { Profile = null });

        AssertSingleError(result, "Profile", "NotNullValidator");
    }

    [Fact]
    public void RejectsUndefinedProfile()
    {
        var result = _validator.Validate(Valid with { Profile = (UserProfile)42 });

        AssertSingleError(result, "Profile", "EnumValidator");
    }

    [Theory]
    [InlineData(UserProfile.Master)]
    [InlineData(UserProfile.Manager)]
    [InlineData(UserProfile.Buyer)]
    [InlineData(UserProfile.Seller)]
    public void AcceptsEveryDefinedProfile(UserProfile profile)
    {
        var result = _validator.Validate(Valid with { Profile = profile });

        Assert.True(result.IsValid);
    }

    [Fact]
    public void AcceptsCommandWithEveryFieldValid()
    {
        var result = _validator.Validate(Valid);

        Assert.True(result.IsValid);
    }

    [Fact]
    public void ReportsEveryInvalidFieldAtOnce()
    {
        var command = new UpdateUserCommand(0, "", "no-at-sign", "111.111.111-11", null, null);

        var result = _validator.Validate(command);

        Assert.Equal(
            ["Cpf", "Email", "FullName", "Id", "Profile", "Status"],
            result.Errors.Select(error => error.PropertyName).Order());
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
