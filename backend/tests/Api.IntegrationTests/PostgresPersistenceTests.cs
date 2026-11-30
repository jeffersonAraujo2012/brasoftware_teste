using Api.IntegrationTests.Fixtures;
using Application.Exceptions;
using Application.Users.Interfaces;
using Domain.Entities;
using Domain.Enums;
using Domain.ValueObjects;
using Infra.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Api.IntegrationTests;

[Collection("PostgreSQL")]
public sealed class PostgresPersistenceTests(PostgresFixture postgres)
{
    private static readonly DateTime CreatedAt = new(2026, 1, 1, 10, 0, 0, DateTimeKind.Utc);
    private static readonly Guid IdentityId = Guid.Parse("6f1d2a8e-3c4b-4d5e-9f60-7a8b9c0d1e2f");

    [Fact]
    public async Task MigrationCreatesUsersWithUtcTimestamp()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        var user = NewUser(status: UserStatus.Inactive);

        await InsertAsync(factory, user);

        await using var scope = factory.Services.CreateAsyncScope();
        var reader = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        var reloaded = await reader.GetByIdAsync(user.Id, CancellationToken.None);

        Assert.NotNull(reloaded);
        Assert.Equal("01234567890", reloaded.Cpf.Value);
        Assert.Equal(CreatedAt, reloaded.CreatedAt);
        Assert.Equal(DateTimeKind.Utc, reloaded.CreatedAt.Kind);
        Assert.Equal(UserStatus.Inactive, reloaded.Status);
    }

    [Theory]
    [InlineData(UserProfile.Master, "master")]
    [InlineData(UserProfile.Manager, "manager")]
    [InlineData(UserProfile.Buyer, "buyer")]
    [InlineData(UserProfile.Seller, "seller")]
    public async Task ProfileAndLoginAccountAreStoredAndReadBack(UserProfile profile, string storedValue)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        var user = NewUser(profile: profile);
        user.LinkIdentity(IdentityId);

        await InsertAsync(factory, user);

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<UserManagementDbContext>();
        var reloaded = await database.Users.AsNoTracking().SingleAsync(stored => stored.Id == user.Id);
        Assert.Equal(profile, reloaded.Profile);
        Assert.Equal(IdentityId, reloaded.IdentityId);
        var raw = await database.Database
            .SqlQuery<string>($"SELECT profile AS \"Value\" FROM users WHERE id = {user.Id}")
            .SingleAsync();
        Assert.Equal(storedValue, raw);
    }

    [Theory]
    [InlineData("PERSON@EXAMPLE.TEST", "12345678909", "email")]
    [InlineData("other@example.test", "012.345.678-90", "cpf")]
    public async Task UniqueIndexesReportConflictField(string email, string cpf, string expectedField)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        await InsertAsync(factory, NewUser());
        var candidate = User.Create("Another Person", Email.Create(email), Cpf.Create(cpf),
            CreatedAt, UserStatus.Active, UserProfile.Seller);

        var error = await Assert.ThrowsAsync<UserConflictException>(() => InsertAsync(factory, candidate));

        Assert.Equal(expectedField, error.Field);
    }

    [Fact]
    public async Task TwoUsersCannotShareALoginAccount()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        var first = NewUser();
        first.LinkIdentity(IdentityId);
        await InsertAsync(factory, first);
        var second = User.Create("Another Person", Email.Create("other@example.test"), Cpf.Create("52998224725"),
            CreatedAt, UserStatus.Active, UserProfile.Seller);
        second.LinkIdentity(IdentityId);

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => InsertAsync(factory, second));

        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(error.InnerException).SqlState);
    }

    [Theory]
    [InlineData("status", "pending")]
    [InlineData("profile", "admin")]
    public async Task MigrationRejectsValuesOutsideTheContractAtDatabase(string column, string value)
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        var user = NewUser();
        await InsertAsync(factory, user);

        await using var scope = factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<UserManagementDbContext>();
        // The column name comes from the test data, never from input, so it can be part of the SQL text.
#pragma warning disable EF1002
        var error = await Assert.ThrowsAsync<PostgresException>(() =>
            database.Database.ExecuteSqlRawAsync($"UPDATE users SET {column} = @value WHERE id = @id",
                new NpgsqlParameter("value", value), new NpgsqlParameter("id", user.Id)));
#pragma warning restore EF1002

        Assert.Equal(PostgresErrorCodes.CheckViolation, error.SqlState);
    }

    [Fact]
    public async Task FindsWhetherAProfileHasAnyUser()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        await InsertAsync(factory, NewUser(profile: UserProfile.Manager));

        await using var scope = factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IUserRepository>();

        Assert.True(await repository.AnyWithProfileAsync(UserProfile.Manager, CancellationToken.None));
        Assert.False(await repository.AnyWithProfileAsync(UserProfile.Master, CancellationToken.None));
    }

    [Fact]
    public async Task UpdateOfConcurrentlyDeletedUserReportsNotFound()
    {
        await using var factory = await ApiFactory.CreateAsync(postgres);
        var user = NewUser();
        await InsertAsync(factory, user);

        await using var reader = factory.Services.CreateAsyncScope();
        var repository = reader.ServiceProvider.GetRequiredService<IUserRepository>();
        var original = await repository.GetByIdAsync(user.Id, CancellationToken.None);
        Assert.NotNull(original);

        await using var writer = factory.Services.CreateAsyncScope();
        var deletingRepository = writer.ServiceProvider.GetRequiredService<IUserRepository>();
        var deleted = await deletingRepository.GetByIdAsync(user.Id, CancellationToken.None);
        Assert.NotNull(deleted);
        await deletingRepository.DeleteAsync(deleted, CancellationToken.None);

        original.Update("Changed Name", original.Email, original.Cpf, UserStatus.Inactive, UserProfile.Buyer);

        await Assert.ThrowsAsync<UserNotFoundException>(() => repository.UpdateAsync(original, CancellationToken.None));
    }

    private static User NewUser(UserStatus status = UserStatus.Active, UserProfile profile = UserProfile.Seller)
        => User.Create("Sample Person", Email.Create("person@example.test"), Cpf.Create("01234567890"),
            CreatedAt, status, profile);

    private static async Task InsertAsync(ApiFactory factory, User user)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IUserRepository>();
        await repository.AddAsync(user, CancellationToken.None);
    }
}
