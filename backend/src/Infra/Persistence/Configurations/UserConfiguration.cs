using Domain.Entities;
using Domain.Enums;
using Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infra.Persistence.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<User>
{
    internal const string EmailIndex = "ux_users_email";
    internal const string CpfIndex = "ux_users_cpf";
    internal const string IdentityIndex = "ux_users_identity_id";

    // Text values stored in the profile column, the same as the API contract and the Keycloak roles.
    internal static readonly IReadOnlyDictionary<UserProfile, string> ProfileValues = new Dictionary<UserProfile, string>
    {
        [UserProfile.Master] = "master",
        [UserProfile.Manager] = "manager",
        [UserProfile.Buyer] = "buyer",
        [UserProfile.Seller] = "seller"
    };

    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.ToTable("users", table =>
        {
            table.HasCheckConstraint("ck_users_status", "status IN ('active', 'inactive')");
            table.HasCheckConstraint("ck_users_profile", "profile IN ('master', 'manager', 'buyer', 'seller')");
        });
        builder.HasKey(user => user.Id).HasName("pk_users");

        builder.Property(user => user.Id).HasColumnName("id").UseIdentityByDefaultColumn();
        builder.Property(user => user.FullName).HasColumnName("full_name").HasMaxLength(User.MaxFullNameLength).IsRequired();
        builder.Property(user => user.Email).HasColumnName("email").HasMaxLength(Email.MaxLength)
            .HasConversion(email => email.Value, value => Email.Create(value))
            .IsRequired();
        builder.Property(user => user.Cpf).HasColumnName("cpf").HasMaxLength(Cpf.Length)
            .HasConversion(cpf => cpf.Value, value => Cpf.Create(value))
            .IsRequired();
        builder.Property(user => user.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone");
        builder.Property(user => user.Status).HasColumnName("status").HasMaxLength(8)
            .HasConversion(
                status => status == UserStatus.Active ? "active" : "inactive",
                value => value == "active" ? UserStatus.Active : UserStatus.Inactive)
            .IsRequired();
        builder.Property(user => user.Profile).HasColumnName("profile").HasMaxLength(8)
            .HasConversion(
                profile => ProfileValues[profile],
                value => ProfileValues.Single(pair => pair.Value == value).Key)
            .IsRequired();
        builder.Property(user => user.IdentityId).HasColumnName("identity_id");

        builder.HasIndex(user => user.Email).IsUnique().HasDatabaseName(EmailIndex);
        builder.HasIndex(user => user.Cpf).IsUnique().HasDatabaseName(CpfIndex);
        builder.HasIndex(user => user.IdentityId).IsUnique().HasDatabaseName(IdentityIndex);
    }
}
