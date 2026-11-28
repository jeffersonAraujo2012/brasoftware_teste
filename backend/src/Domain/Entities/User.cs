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

    public static User Create(string fullName, Email email, Cpf cpf, DateTime createdAt, UserStatus status)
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
            Status = status
        };
    }

    public void Update(string fullName, Email email, Cpf cpf, UserStatus status)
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

        FullName = normalizedName;
        Email = email;
        Cpf = cpf;
        Status = status;
    }
}
