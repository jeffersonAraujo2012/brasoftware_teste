using Domain.Enums;
using Domain.Exceptions;
using Domain.ValueObjects;

namespace Domain.Entities;

public sealed class User : Entity
{
    public const int MaxFullNameLength = 150;

    private User()
    {
    }

    public string FullName { get; private set; } = string.Empty;
    public Email Email { get; private set; } = null!;
    public Cpf Cpf { get; private set; } = null!;
    public DateTime CreatedAt { get; private set; }
    public UserStatus Status { get; private set; }
    public UserProfile Profile { get; private set; }

    // Id of the login account in the identity provider. Null for users created before login existed,
    // such as seeded users, which cannot sign in.
    public Guid? IdentityId { get; private set; }

    public static User Create(
        string fullName, Email email, Cpf cpf, DateTime createdAt, UserStatus status, UserProfile profile)
    {
        ArgumentNullException.ThrowIfNull(fullName);
        ArgumentNullException.ThrowIfNull(email);
        ArgumentNullException.ThrowIfNull(cpf);
        var normalizedName = fullName.Trim();

        if (normalizedName.Length is 0 or > MaxFullNameLength)
        {
            throw new DomainException($"Full name is required and must be at most {MaxFullNameLength} characters.");
        }

        if (!Enum.IsDefined(status))
        {
            throw new DomainException("Status is invalid.");
        }

        if (!Enum.IsDefined(profile))
        {
            throw new DomainException("Profile is invalid.");
        }

        if (createdAt.Kind != DateTimeKind.Utc)
        {
            throw new DomainException("Creation date must be in UTC.");
        }

        return new User
        {
            FullName = normalizedName,
            Email = email,
            Cpf = cpf,
            CreatedAt = createdAt,
            Status = status,
            Profile = profile
        };
    }

    public void Update(string fullName, Email email, Cpf cpf, UserStatus status, UserProfile profile)
    {
        ArgumentNullException.ThrowIfNull(fullName);
        ArgumentNullException.ThrowIfNull(email);
        ArgumentNullException.ThrowIfNull(cpf);
        var normalizedName = fullName.Trim();

        if (normalizedName.Length is 0 or > MaxFullNameLength)
        {
            throw new DomainException($"Full name is required and must be at most {MaxFullNameLength} characters.");
        }

        if (!Enum.IsDefined(status))
        {
            throw new DomainException("Status is invalid.");
        }

        if (!Enum.IsDefined(profile))
        {
            throw new DomainException("Profile is invalid.");
        }

        FullName = normalizedName;
        Email = email;
        Cpf = cpf;
        Status = status;
        Profile = profile;
    }

    // A user is linked to one login account for life; linking twice would orphan the first account.
    public void LinkIdentity(Guid identityId)
    {
        if (identityId == Guid.Empty)
        {
            throw new DomainException("Identity id is required.");
        }

        if (IdentityId is not null)
        {
            throw new DomainException("User is already linked to a login account.");
        }

        IdentityId = identityId;
    }
}
