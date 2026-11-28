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
    private const string CreatedAtError = "Creation date must be in UTC.";

    private static readonly DateTime CreatedAt = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Email ValidEmail = Email.Create("person@example.test");
    private static readonly Cpf ValidCpf = Cpf.Create("01234567890");

    // ArgumentNullException.ThrowIfNull(fullName);

    [Fact]
    public void RejectsNullFullName()
    {
        var error = Assert.Throws<ArgumentNullException>(() =>
            User.Create(null!, ValidEmail, ValidCpf, CreatedAt, UserStatus.Active));

        Assert.Equal("fullName", error.ParamName);
    }

    // ArgumentNullException.ThrowIfNull(email);

    [Fact]
    public void RejectsNullEmail()
    {
        var error = Assert.Throws<ArgumentNullException>(() =>
            User.Create("Sample Person", null!, ValidCpf, CreatedAt, UserStatus.Active));

        Assert.Equal("email", error.ParamName);
    }

    // ArgumentNullException.ThrowIfNull(cpf);

    [Fact]
    public void RejectsNullCpf()
    {
        var error = Assert.Throws<ArgumentNullException>(() =>
            User.Create("Sample Person", ValidEmail, null!, CreatedAt, UserStatus.Active));

        Assert.Equal("cpf", error.ParamName);
    }

    // var normalizedName = fullName.Trim();

    [Fact]
    public void TrimsSpacesAroundFullName()
    {
        var user = User.Create("  Sample Person  ", ValidEmail, ValidCpf, CreatedAt, UserStatus.Active);

        Assert.Equal("Sample Person", user.FullName);
    }

    [Fact]
    public void KeepsSpacesInsideFullName()
    {
        var user = User.Create("Sample  Person", ValidEmail, ValidCpf, CreatedAt, UserStatus.Active);

        Assert.Equal("Sample  Person", user.FullName);
    }

    // if (normalizedName.Length is 0 or > MaxFullNameLength) throw

    [Fact]
    public void RejectsEmptyFullName()
    {
        var error = Assert.Throws<DomainException>(() =>
            User.Create("", ValidEmail, ValidCpf, CreatedAt, UserStatus.Active));

        Assert.Equal(FullNameError, error.Message);
    }

    [Fact]
    public void RejectsFullNameWithOnlySpaces()
    {
        var error = Assert.Throws<DomainException>(() =>
            User.Create("   ", ValidEmail, ValidCpf, CreatedAt, UserStatus.Active));

        Assert.Equal(FullNameError, error.Message);
    }

    [Fact]
    public void RejectsFullNameLongerThanMaximum()
    {
        var fullName = new string('x', User.MaxFullNameLength + 1);

        var error = Assert.Throws<DomainException>(() =>
            User.Create(fullName, ValidEmail, ValidCpf, CreatedAt, UserStatus.Active));

        Assert.Equal(FullNameError, error.Message);
    }

    [Fact]
    public void AcceptsFullNameAtMaximumLength()
    {
        var fullName = new string('x', User.MaxFullNameLength);

        var user = User.Create(fullName, ValidEmail, ValidCpf, CreatedAt, UserStatus.Active);

        Assert.Equal(fullName, user.FullName);
    }

    [Fact]
    public void MeasuresFullNameLengthAfterTrimming()
    {
        var fullName = new string('x', User.MaxFullNameLength);

        var user = User.Create($"  {fullName}  ", ValidEmail, ValidCpf, CreatedAt, UserStatus.Active);

        Assert.Equal(fullName, user.FullName);
    }

    // if (!Enum.IsDefined(status)) throw

    [Fact]
    public void RejectsUndefinedStatus()
    {
        var error = Assert.Throws<DomainException>(() =>
            User.Create("Sample Person", ValidEmail, ValidCpf, CreatedAt, (UserStatus)42));

        Assert.Equal(StatusError, error.Message);
    }

    [Theory]
    [InlineData(UserStatus.Active)]
    [InlineData(UserStatus.Inactive)]
    public void AcceptsEveryDefinedStatus(UserStatus status)
    {
        var user = User.Create("Sample Person", ValidEmail, ValidCpf, CreatedAt, status);

        Assert.Equal(status, user.Status);
    }

    // if (createdAt.Kind != DateTimeKind.Utc) throw

    [Theory]
    [InlineData(DateTimeKind.Unspecified)]
    [InlineData(DateTimeKind.Local)]
    public void RejectsCreationDateThatIsNotUtc(DateTimeKind kind)
    {
        var createdAt = DateTime.SpecifyKind(CreatedAt, kind);

        var error = Assert.Throws<DomainException>(() =>
            User.Create("Sample Person", ValidEmail, ValidCpf, createdAt, UserStatus.Active));

        Assert.Equal(CreatedAtError, error.Message);
    }

    // return new User { FullName, Email, Cpf, CreatedAt, Status }

    [Fact]
    public void AssignsEveryField()
    {
        var user = User.Create("Sample Person", ValidEmail, ValidCpf, CreatedAt, UserStatus.Inactive);

        Assert.Equal("Sample Person", user.FullName);
        Assert.Equal(ValidEmail, user.Email);
        Assert.Equal(ValidCpf, user.Cpf);
        Assert.Equal(CreatedAt, user.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, user.CreatedAt.Kind);
        Assert.Equal(UserStatus.Inactive, user.Status);
    }

    [Fact]
    public void LeavesIdForTheDatabaseToAssign()
    {
        var user = User.Create("Sample Person", ValidEmail, ValidCpf, CreatedAt, UserStatus.Active);

        Assert.Equal(0, user.Id);
    }
}
