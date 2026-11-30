using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using Domain.ValueObjects;

namespace Application.Tests.Entities;

// Tests follow User.Update from top to bottom: each section covers the next step the method executes.
// Every rejection also checks that the user kept its original data.
public sealed class UserUpdateTests
{
    private const string FullNameError = "Full name is required and must be at most 150 characters.";
    private const string StatusError = "Status is invalid.";
    private const string ProfileError = "Profile is invalid.";

    private static readonly DateTime CreatedAt = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Email OriginalEmail = Email.Create("person@example.test");
    private static readonly Cpf OriginalCpf = Cpf.Create("01234567890");
    private static readonly Email NewEmail = Email.Create("new@example.test");
    private static readonly Cpf NewCpf = Cpf.Create("52998224725");
    private static readonly Guid IdentityId = Guid.Parse("6f1d2a8e-3c4b-4d5e-9f60-7a8b9c0d1e2f");

    [Fact]
    public void RejectsNullFullName()
    {
        var user = CreateUser();

        var error = Assert.Throws<ArgumentNullException>(() =>
            user.Update(null!, NewEmail, NewCpf, UserStatus.Inactive, UserProfile.Buyer));

        Assert.Equal("fullName", error.ParamName);
        AssertKeepsOriginalData(user);
    }

    [Fact]
    public void RejectsNullEmail()
    {
        var user = CreateUser();

        var error = Assert.Throws<ArgumentNullException>(() =>
            user.Update("New Name", null!, NewCpf, UserStatus.Inactive, UserProfile.Buyer));

        Assert.Equal("email", error.ParamName);
        AssertKeepsOriginalData(user);
    }

    [Fact]
    public void RejectsNullCpf()
    {
        var user = CreateUser();

        var error = Assert.Throws<ArgumentNullException>(() =>
            user.Update("New Name", NewEmail, null!, UserStatus.Inactive, UserProfile.Buyer));

        Assert.Equal("cpf", error.ParamName);
        AssertKeepsOriginalData(user);
    }

    [Fact]
    public void TrimsSpacesAroundFullName()
    {
        var user = CreateUser();

        user.Update("  New Name  ", NewEmail, NewCpf, UserStatus.Inactive, UserProfile.Buyer);

        Assert.Equal("New Name", user.FullName);
    }

    [Fact]
    public void KeepsSpacesInsideFullName()
    {
        var user = CreateUser();

        user.Update("New  Name", NewEmail, NewCpf, UserStatus.Inactive, UserProfile.Buyer);

        Assert.Equal("New  Name", user.FullName);
    }

    [Fact]
    public void RejectsEmptyFullName()
    {
        var user = CreateUser();

        var error = Assert.Throws<DomainException>(() =>
            user.Update("", NewEmail, NewCpf, UserStatus.Inactive, UserProfile.Buyer));

        Assert.Equal(FullNameError, error.Message);
        AssertKeepsOriginalData(user);
    }

    [Fact]
    public void RejectsFullNameWithOnlySpaces()
    {
        var user = CreateUser();

        var error = Assert.Throws<DomainException>(() =>
            user.Update("   ", NewEmail, NewCpf, UserStatus.Inactive, UserProfile.Buyer));

        Assert.Equal(FullNameError, error.Message);
        AssertKeepsOriginalData(user);
    }

    [Fact]
    public void RejectsFullNameLongerThanMaximum()
    {
        var user = CreateUser();
        var fullName = new string('x', User.MaxFullNameLength + 1);

        var error = Assert.Throws<DomainException>(() =>
            user.Update(fullName, NewEmail, NewCpf, UserStatus.Inactive, UserProfile.Buyer));

        Assert.Equal(FullNameError, error.Message);
        AssertKeepsOriginalData(user);
    }

    [Fact]
    public void AcceptsFullNameAtMaximumLength()
    {
        var user = CreateUser();
        var fullName = new string('x', User.MaxFullNameLength);

        user.Update(fullName, NewEmail, NewCpf, UserStatus.Inactive, UserProfile.Buyer);

        Assert.Equal(fullName, user.FullName);
    }

    [Fact]
    public void MeasuresFullNameLengthAfterTrimming()
    {
        var user = CreateUser();
        var fullName = new string('x', User.MaxFullNameLength);

        user.Update($"  {fullName}  ", NewEmail, NewCpf, UserStatus.Inactive, UserProfile.Buyer);

        Assert.Equal(fullName, user.FullName);
    }

    [Fact]
    public void RejectsUndefinedStatus()
    {
        var user = CreateUser();

        var error = Assert.Throws<DomainException>(() =>
            user.Update("New Name", NewEmail, NewCpf, (UserStatus)42, UserProfile.Buyer));

        Assert.Equal(StatusError, error.Message);
        AssertKeepsOriginalData(user);
    }

    [Theory]
    [InlineData(UserStatus.Active)]
    [InlineData(UserStatus.Inactive)]
    public void AcceptsEveryDefinedStatus(UserStatus status)
    {
        var user = CreateUser();

        user.Update("New Name", NewEmail, NewCpf, status, UserProfile.Buyer);

        Assert.Equal(status, user.Status);
    }

    [Fact]
    public void RejectsUndefinedProfile()
    {
        var user = CreateUser();

        var error = Assert.Throws<DomainException>(() =>
            user.Update("New Name", NewEmail, NewCpf, UserStatus.Inactive, (UserProfile)42));

        Assert.Equal(ProfileError, error.Message);
        AssertKeepsOriginalData(user);
    }

    [Theory]
    [InlineData(UserProfile.Master)]
    [InlineData(UserProfile.Manager)]
    [InlineData(UserProfile.Buyer)]
    [InlineData(UserProfile.Seller)]
    public void AcceptsEveryDefinedProfile(UserProfile profile)
    {
        var user = CreateUser();

        user.Update("New Name", NewEmail, NewCpf, UserStatus.Inactive, profile);

        Assert.Equal(profile, user.Profile);
    }

    [Fact]
    public void AssignsEveryEditableField()
    {
        var user = CreateUser();

        user.Update("New Name", NewEmail, NewCpf, UserStatus.Inactive, UserProfile.Buyer);

        Assert.Equal("New Name", user.FullName);
        Assert.Equal(NewEmail, user.Email);
        Assert.Equal(NewCpf, user.Cpf);
        Assert.Equal(UserStatus.Inactive, user.Status);
        Assert.Equal(UserProfile.Buyer, user.Profile);
    }

    [Fact]
    public void KeepsCreationDateIdAndLoginAccount()
    {
        var user = CreateUser();
        var originalId = user.Id;

        user.Update("New Name", NewEmail, NewCpf, UserStatus.Inactive, UserProfile.Buyer);

        Assert.Equal(CreatedAt, user.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, user.CreatedAt.Kind);
        Assert.Equal(originalId, user.Id);
        Assert.Equal(IdentityId, user.IdentityId);
    }

    private static User CreateUser()
    {
        var user = User.Create("Sample Person", OriginalEmail, OriginalCpf, CreatedAt, UserStatus.Active, UserProfile.Seller);
        user.LinkIdentity(IdentityId);
        return user;
    }

    private static void AssertKeepsOriginalData(User user)
    {
        Assert.Equal("Sample Person", user.FullName);
        Assert.Equal(OriginalEmail, user.Email);
        Assert.Equal(OriginalCpf, user.Cpf);
        Assert.Equal(CreatedAt, user.CreatedAt);
        Assert.Equal(UserStatus.Active, user.Status);
        Assert.Equal(UserProfile.Seller, user.Profile);
        Assert.Equal(IdentityId, user.IdentityId);
    }
}
