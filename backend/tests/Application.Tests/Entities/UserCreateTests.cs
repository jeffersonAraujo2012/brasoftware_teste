using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using Domain.ValueObjects;

namespace Application.Tests.Entities;

// Tests follow User.Create from top to bottom: each section covers the next step the method executes.
public sealed class UserCreateTests
{
    private const string FullNameError = "Full name is required and must be at most 150 characters.";
    private const string StatusError = "Status is invalid.";
    private const string ProfileError = "Profile is invalid.";
    private const string CreatedAtError = "Creation date must be in UTC.";

    private static readonly DateTime CreatedAt = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Email ValidEmail = Email.Create("person@example.test");
    private static readonly Cpf ValidCpf = Cpf.Create("01234567890");

    [Fact]
    public void RejectsNullFullName()
    {
        var error = Assert.Throws<ArgumentNullException>(() =>
            User.Create(null!, ValidEmail, ValidCpf, CreatedAt, UserStatus.Active, UserProfile.Seller));

        Assert.Equal("fullName", error.ParamName);
    }

    [Fact]
    public void RejectsNullEmail()
    {
        var error = Assert.Throws<ArgumentNullException>(() =>
            User.Create("Sample Person", null!, ValidCpf, CreatedAt, UserStatus.Active, UserProfile.Seller));

        Assert.Equal("email", error.ParamName);
    }

    [Fact]
    public void RejectsNullCpf()
    {
        var error = Assert.Throws<ArgumentNullException>(() =>
            User.Create("Sample Person", ValidEmail, null!, CreatedAt, UserStatus.Active, UserProfile.Seller));

        Assert.Equal("cpf", error.ParamName);
    }

    [Fact]
    public void TrimsSpacesAroundFullName()
    {
        var user = User.Create("  Sample Person  ", ValidEmail, ValidCpf, CreatedAt, UserStatus.Active, UserProfile.Seller);

        Assert.Equal("Sample Person", user.FullName);
    }

    [Fact]
    public void KeepsSpacesInsideFullName()
    {
        var user = User.Create("Sample  Person", ValidEmail, ValidCpf, CreatedAt, UserStatus.Active, UserProfile.Seller);

        Assert.Equal("Sample  Person", user.FullName);
    }

    [Fact]
    public void RejectsEmptyFullName()
    {
        var error = Assert.Throws<DomainException>(() =>
            User.Create("", ValidEmail, ValidCpf, CreatedAt, UserStatus.Active, UserProfile.Seller));

        Assert.Equal(FullNameError, error.Message);
    }

    [Fact]
    public void RejectsFullNameWithOnlySpaces()
    {
        var error = Assert.Throws<DomainException>(() =>
            User.Create("   ", ValidEmail, ValidCpf, CreatedAt, UserStatus.Active, UserProfile.Seller));

        Assert.Equal(FullNameError, error.Message);
    }

    [Fact]
    public void RejectsFullNameLongerThanMaximum()
    {
        var fullName = new string('x', User.MaxFullNameLength + 1);

        var error = Assert.Throws<DomainException>(() =>
            User.Create(fullName, ValidEmail, ValidCpf, CreatedAt, UserStatus.Active, UserProfile.Seller));

        Assert.Equal(FullNameError, error.Message);
    }

    [Fact]
    public void AcceptsFullNameAtMaximumLength()
    {
        var fullName = new string('x', User.MaxFullNameLength);

        var user = User.Create(fullName, ValidEmail, ValidCpf, CreatedAt, UserStatus.Active, UserProfile.Seller);

        Assert.Equal(fullName, user.FullName);
    }

    [Fact]
    public void MeasuresFullNameLengthAfterTrimming()
    {
        var fullName = new string('x', User.MaxFullNameLength);

        var user = User.Create($"  {fullName}  ", ValidEmail, ValidCpf, CreatedAt, UserStatus.Active, UserProfile.Seller);

        Assert.Equal(fullName, user.FullName);
    }

    [Fact]
    public void RejectsUndefinedStatus()
    {
        var error = Assert.Throws<DomainException>(() =>
            User.Create("Sample Person", ValidEmail, ValidCpf, CreatedAt, (UserStatus)42, UserProfile.Seller));

        Assert.Equal(StatusError, error.Message);
    }

    [Theory]
    [InlineData(UserStatus.Active)]
    [InlineData(UserStatus.Inactive)]
    public void AcceptsEveryDefinedStatus(UserStatus status)
    {
        var user = User.Create("Sample Person", ValidEmail, ValidCpf, CreatedAt, status, UserProfile.Seller);

        Assert.Equal(status, user.Status);
    }

    [Fact]
    public void RejectsUndefinedProfile()
    {
        var error = Assert.Throws<DomainException>(() =>
            User.Create("Sample Person", ValidEmail, ValidCpf, CreatedAt, UserStatus.Active, (UserProfile)42));

        Assert.Equal(ProfileError, error.Message);
    }

    [Theory]
    [InlineData(UserProfile.Master)]
    [InlineData(UserProfile.Manager)]
    [InlineData(UserProfile.Buyer)]
    [InlineData(UserProfile.Seller)]
    public void AcceptsEveryDefinedProfile(UserProfile profile)
    {
        var user = User.Create("Sample Person", ValidEmail, ValidCpf, CreatedAt, UserStatus.Active, profile);

        Assert.Equal(profile, user.Profile);
    }

    [Theory]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Local)]
    public void RejectsCreationDateThatIsNotUtc(DateTimeKind kind)
    {
        var createdAt = DateTime.SpecifyKind(CreatedAt, kind);

        var error = Assert.Throws<DomainException>(() =>
            User.Create("Sample Person", ValidEmail, ValidCpf, createdAt, UserStatus.Active, UserProfile.Seller));

        Assert.Equal(CreatedAtError, error.Message);
    }

    [Fact]
    public void AssignsEveryField()
    {
        var user = User.Create("Sample Person", ValidEmail, ValidCpf, CreatedAt, UserStatus.Inactive, UserProfile.Buyer);

        Assert.Equal("Sample Person", user.FullName);
        Assert.Equal(ValidEmail, user.Email);
        Assert.Equal(ValidCpf, user.Cpf);
        Assert.Equal(CreatedAt, user.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, user.CreatedAt.Kind);
        Assert.Equal(UserStatus.Inactive, user.Status);
        Assert.Equal(UserProfile.Buyer, user.Profile);
    }

    [Fact]
    public void LeavesIdForTheDatabaseToAssign()
    {
        var user = User.Create("Sample Person", ValidEmail, ValidCpf, CreatedAt, UserStatus.Active, UserProfile.Seller);

        Assert.Equal(0, user.Id);
    }

    [Fact]
    public void LeavesTheLoginAccountUnlinked()
    {
        var user = User.Create("Sample Person", ValidEmail, ValidCpf, CreatedAt, UserStatus.Active, UserProfile.Seller);

        Assert.Null(user.IdentityId);
    }
}
