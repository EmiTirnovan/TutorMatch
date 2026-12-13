using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Infrastructure.Persistence;
using TutorMatch.Api.Infrastructure.Persistence.Repositories;
using Xunit;

namespace TutorMatch.Tests.Infrastructure.Persistence;

public class SqliteRefreshTokenRepositoryTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly TutorMatchDbContext _dbContext;
    private readonly SqliteRefreshTokenRepository _repository;
    private readonly User _user;

    public SqliteRefreshTokenRepositoryTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<TutorMatchDbContext>()
            .UseSqlite(_connection)
            .Options;

        _dbContext = new TutorMatchDbContext(options);
        _dbContext.Database.Migrate();

        _user = new User(Guid.NewGuid(), "repo.rt@tutormatch.ro", "hash", "Refresh Repo User", "Student");
        _dbContext.Users.Add(_user);
        _dbContext.SaveChanges();

        _repository = new SqliteRefreshTokenRepository(_dbContext);
    }

    public void Dispose()
    {
        _dbContext.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public void Given_AddedRefreshToken_When_QueryingByHashAndUserId_Then_ReturnsPersistedToken()
    {
        var now = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        var token = new RefreshToken(Guid.NewGuid(), _user.Id, "hash-abc", now, now.AddDays(7));

        _repository.Add(token);

        var byHash = _repository.GetByTokenHash("hash-abc");
        var byUser = _repository.GetByUserId(_user.Id);

        byHash.Should().NotBeNull();
        byHash!.Id.Should().Be(token.Id);
        byUser.Should().ContainSingle(t => t.Id == token.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_BlankTokenHash_When_QueryingByHash_Then_ReturnsNull(string blankHash)
    {
        var result = _repository.GetByTokenHash(blankHash);

        result.Should().BeNull();
    }

    [Fact]
    public void Given_ExistingRefreshToken_When_UpdatedAsRevoked_Then_PersistsRevocation()
    {
        var now = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        var token = new RefreshToken(Guid.NewGuid(), _user.Id, "hash-update", now, now.AddDays(7));
        _repository.Add(token);

        token.Revoke(now.AddHours(1), "hash-next");
        _repository.Update(token);

        var persisted = _repository.GetByTokenHash("hash-update");
        persisted!.IsRevoked.Should().BeTrue();
        persisted.ReplacedByTokenHash.Should().Be("hash-next");
    }

    [Fact]
    public void Given_MultipleActiveTokensForUser_When_RevokingAllForUser_Then_RevokesOnlyActiveTokens()
    {
        var now = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        var active1 = new RefreshToken(Guid.NewGuid(), _user.Id, "hash-active-1", now, now.AddDays(7));
        var active2 = new RefreshToken(Guid.NewGuid(), _user.Id, "hash-active-2", now, now.AddDays(7));
        var alreadyRevoked = new RefreshToken(Guid.NewGuid(), _user.Id, "hash-revoked", now, now.AddDays(7));
        alreadyRevoked.Revoke(now.AddMinutes(5));
        _repository.Add(active1);
        _repository.Add(active2);
        _repository.Add(alreadyRevoked);

        var revokeTime = now.AddHours(2);
        _repository.RevokeAllForUser(_user.Id, revokeTime);

        var tokens = _repository.GetByUserId(_user.Id);
        tokens.Should().OnlyContain(t => t.IsRevoked);
        tokens.Single(t => t.TokenHash == "hash-active-1").RevokedAt.Should().Be(revokeTime);
        tokens.Single(t => t.TokenHash == "hash-active-2").RevokedAt.Should().Be(revokeTime);
        tokens.Single(t => t.TokenHash == "hash-revoked").RevokedAt.Should().Be(now.AddMinutes(5));
    }

    [Fact]
    public void Given_UserWithNoActiveTokens_When_RevokingAllForUser_Then_CompletesWithoutError()
    {
        var now = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

        var act = () => _repository.RevokeAllForUser(Guid.NewGuid(), now);

        act.Should().NotThrow();
    }
}
