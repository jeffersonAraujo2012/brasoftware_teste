using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using Domain.ValueObjects;

namespace Application.Tests.Entities;

public sealed class UserTests
{
    private static readonly DateTime CreatedAt = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Email OriginalEmail = Email.Create("person@example.test");
    private static readonly Cpf OriginalCpf = Cpf.Create("01234567890");

    [Fact]
    public void CreateTrimsFullName()
    {
        var user = User.Create("  Sample Person  ", OriginalEmail, OriginalCpf, CreatedAt, UserStatus.Active);

        Assert.Equal("Sample Person", user.FullName);
        Assert.Equal(OriginalEmail, user.Email);
        Assert.Equal(OriginalCpf, user.Cpf);
    }

    [Fact]
    public void UpdateKeepsCreationDate()
    {
        var user = User.Create("Sample Person", OriginalEmail, OriginalCpf, CreatedAt, UserStatus.Active);

        user.Update(" New Name ", Email.Create("new@example.test"), Cpf.Create("529.982.247-25"), UserStatus.Inactive);

        Assert.Equal(CreatedAt, user.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, user.CreatedAt.Kind);
        Assert.Equal("New Name", user.FullName);
        Assert.Equal("new@example.test", user.Email.Value);
        Assert.Equal("52998224725", user.Cpf.Value);
        Assert.Equal(UserStatus.Inactive, user.Status);
    }

    [Fact]
    public void CreateRejectsNonUtcTime()
    {
        Assert.Throws<DomainException>(() =>
            User.Create("Sample Person", OriginalEmail, OriginalCpf,
                DateTime.SpecifyKind(CreatedAt, DateTimeKind.Unspecified), UserStatus.Active));
    }

    [Fact]
    public void CreateRejectsInvalidProfile()
    {
        Assert.Throws<DomainException>(() =>
            User.Create("   ", OriginalEmail, OriginalCpf, CreatedAt, UserStatus.Active));
        Assert.Throws<DomainException>(() =>
            User.Create(new string('x', User.MaxFullNameLength + 1), OriginalEmail, OriginalCpf, CreatedAt, UserStatus.Active));
        Assert.Throws<DomainException>(() =>
            User.Create("Sample Person", OriginalEmail, OriginalCpf, CreatedAt, (UserStatus)42));
        Assert.Throws<ArgumentNullException>(() =>
            User.Create("Sample Person", null!, OriginalCpf, CreatedAt, UserStatus.Active));
        Assert.Throws<ArgumentNullException>(() =>
            User.Create("Sample Person", OriginalEmail, null!, CreatedAt, UserStatus.Active));
    }

    [Fact]
    public void CreateAcceptsFullNameAtMaximumLength()
    {
        var fullName = new string('x', User.MaxFullNameLength);

        var user = User.Create(fullName, OriginalEmail, OriginalCpf, CreatedAt, UserStatus.Active);

        Assert.Equal(fullName, user.FullName);
    }

    [Fact]
    public void UpdateRejectsInvalidProfileWithoutChangingUser()
    {
        var user = User.Create("Sample Person", OriginalEmail, OriginalCpf, CreatedAt, UserStatus.Active);
        var newEmail = Email.Create("new@example.test");
        var newCpf = Cpf.Create("52998224725");

        Assert.Throws<DomainException>(() => user.Update("   ", newEmail, newCpf, UserStatus.Inactive));
        Assert.Throws<DomainException>(() =>
            user.Update(new string('x', User.MaxFullNameLength + 1), newEmail, newCpf, UserStatus.Inactive));
        Assert.Throws<DomainException>(() => user.Update("New Name", newEmail, newCpf, (UserStatus)42));
        Assert.Throws<ArgumentNullException>(() => user.Update("New Name", null!, newCpf, UserStatus.Inactive));
        Assert.Throws<ArgumentNullException>(() => user.Update("New Name", newEmail, null!, UserStatus.Inactive));

        Assert.Equal("Sample Person", user.FullName);
        Assert.Equal(OriginalEmail, user.Email);
        Assert.Equal(OriginalCpf, user.Cpf);
        Assert.Equal(UserStatus.Active, user.Status);
    }

    [Fact]
    public void UpdateAcceptsFullNameAtMaximumLength()
    {
        var user = User.Create("Sample Person", OriginalEmail, OriginalCpf, CreatedAt, UserStatus.Active);
        var fullName = new string('x', User.MaxFullNameLength);

        user.Update(fullName, OriginalEmail, OriginalCpf, UserStatus.Active);

        Assert.Equal(fullName, user.FullName);
    }
}
