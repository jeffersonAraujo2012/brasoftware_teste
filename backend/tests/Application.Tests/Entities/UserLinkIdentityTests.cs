using Domain.Entities;
using Domain.Enums;
using Domain.Exceptions;
using Domain.ValueObjects;

namespace Application.Tests.Entities;

// Tests follow User.LinkIdentity from top to bottom.
public sealed class UserLinkIdentityTests
{
    private static readonly Guid IdentityId = Guid.Parse("6f1d2a8e-3c4b-4d5e-9f60-7a8b9c0d1e2f");
    private static readonly Guid OtherIdentityId = Guid.Parse("0b9a8c7d-6e5f-4a3b-8c2d-1e0f9a8b7c6d");

    [Fact]
    public void RejectsEmptyIdentityId()
    {
        var user = CreateUser();

        var error = Assert.Throws<DomainException>(() => user.LinkIdentity(Guid.Empty));

        Assert.Equal("Identity id is required.", error.Message);
        Assert.Null(user.IdentityId);
    }

    [Fact]
    public void RejectsLinkingTwice()
    {
        var user = CreateUser();
        user.LinkIdentity(IdentityId);

        var error = Assert.Throws<DomainException>(() => user.LinkIdentity(OtherIdentityId));

        Assert.Equal("User is already linked to a login account.", error.Message);
        Assert.Equal(IdentityId, user.IdentityId);
    }

    [Fact]
    public void AssignsTheIdentityId()
    {
        var user = CreateUser();

        user.LinkIdentity(IdentityId);

        Assert.Equal(IdentityId, user.IdentityId);
    }

    [Fact]
    public void KeepsEveryOtherField()
    {
        var user = CreateUser();

        user.LinkIdentity(IdentityId);

        Assert.Equal("Sample Person", user.FullName);
        Assert.Equal(Email.Create("person@example.test"), user.Email);
        Assert.Equal(Cpf.Create("01234567890"), user.Cpf);
        Assert.Equal(UserStatus.Active, user.Status);
        Assert.Equal(UserProfile.Seller, user.Profile);
    }

    private static User CreateUser()
        => User.Create("Sample Person", Email.Create("person@example.test"), Cpf.Create("01234567890"),
            new DateTime(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc), UserStatus.Active, UserProfile.Seller);
}
