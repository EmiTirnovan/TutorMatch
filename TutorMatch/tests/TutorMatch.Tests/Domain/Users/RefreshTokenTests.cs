using FluentAssertions;
using TutorMatch.Api.Domain.Users;
using Xunit;

namespace TutorMatch.Tests.Domain.Users;

public class RefreshTokenTests
{
    [Fact]
    public void Given_ValidArguments_When_CreatingRefreshToken_Then_SetsPropertiesAndIsActive()
    {
        var id = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var createdAt = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        var expiresAt = createdAt.AddDays(7);

        var token = new RefreshToken(id, userId, "  abc123hash  ", createdAt, expiresAt);

        token.Id.Should().Be(id);
        token.UserId.Should().Be(userId);
        token.TokenHash.Should().Be("abc123hash");
        token.CreatedAt.Should().Be(createdAt);
        token.ExpiresAt.Should().Be(expiresAt);
        token.RevokedAt.Should().BeNull();
        token.ReplacedByTokenHash.Should().BeNull();
        token.IsRevoked.Should().BeFalse();
        token.IsExpired(createdAt.AddDays(1)).Should().BeFalse();
        token.IsActive(createdAt.AddDays(1)).Should().BeTrue();
    }

    [Fact]
    public void Given_EmptyId_When_CreatingRefreshToken_Then_ThrowsArgumentException()
    {
        var createdAt = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

        var act = () => new RefreshToken(Guid.Empty, Guid.NewGuid(), "hash", createdAt, createdAt.AddDays(1));

        act.Should().Throw<ArgumentException>().WithParameterName("id");
    }

    [Fact]
    public void Given_EmptyUserId_When_CreatingRefreshToken_Then_ThrowsArgumentException()
    {
        var createdAt = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

        var act = () => new RefreshToken(Guid.NewGuid(), Guid.Empty, "hash", createdAt, createdAt.AddDays(1));

        act.Should().Throw<ArgumentException>().WithParameterName("userId");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_BlankTokenHash_When_CreatingRefreshToken_Then_ThrowsArgumentException(string tokenHash)
    {
        var createdAt = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

        var act = () => new RefreshToken(Guid.NewGuid(), Guid.NewGuid(), tokenHash, createdAt, createdAt.AddDays(1));

        act.Should().Throw<ArgumentException>().WithParameterName("tokenHash");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void Given_ExpirationNotAfterCreation_When_CreatingRefreshToken_Then_ThrowsArgumentException(int minuteOffset)
    {
        var createdAt = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);

        var act = () => new RefreshToken(Guid.NewGuid(), Guid.NewGuid(), "hash", createdAt, createdAt.AddMinutes(minuteOffset));

        act.Should().Throw<ArgumentException>().WithParameterName("expiresAt");
    }

    [Fact]
    public void Given_CurrentTimeAtOrAfterExpiration_When_CheckingExpiration_Then_ReturnsExpiredAndInactive()
    {
        var createdAt = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        var expiresAt = createdAt.AddDays(7);
        var token = new RefreshToken(Guid.NewGuid(), Guid.NewGuid(), "hash", createdAt, expiresAt);

        var isExpiredAtBoundary = token.IsExpired(expiresAt);
        var isActiveAtBoundary = token.IsActive(expiresAt);

        isExpiredAtBoundary.Should().BeTrue();
        isActiveAtBoundary.Should().BeFalse();
    }

    [Fact]
    public void Given_ActiveToken_When_RevokedWithReplacement_Then_MarksRevokedAndStoresReplacementHash()
    {
        var createdAt = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        var revokedAt = createdAt.AddHours(1);
        var token = new RefreshToken(Guid.NewGuid(), Guid.NewGuid(), "hash-1", createdAt, createdAt.AddDays(7));

        token.Revoke(revokedAt, "  hash-2  ");

        token.IsRevoked.Should().BeTrue();
        token.RevokedAt.Should().Be(revokedAt);
        token.ReplacedByTokenHash.Should().Be("hash-2");
        token.IsActive(revokedAt).Should().BeFalse();
    }

    [Fact]
    public void Given_AlreadyRevokedToken_When_RevokedAgain_Then_PreservesOriginalRevocationState()
    {
        var createdAt = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        var firstRevokedAt = createdAt.AddHours(1);
        var token = new RefreshToken(Guid.NewGuid(), Guid.NewGuid(), "hash-1", createdAt, createdAt.AddDays(7));
        token.Revoke(firstRevokedAt, "hash-2");

        token.Revoke(firstRevokedAt.AddHours(2), "hash-3");

        token.RevokedAt.Should().Be(firstRevokedAt);
        token.ReplacedByTokenHash.Should().Be("hash-2");
    }

    [Fact]
    public void Given_ActiveToken_When_RevokedWithWhitespaceReplacement_Then_SetsReplacementHashToNull()
    {
        var createdAt = new DateTime(2026, 12, 13, 12, 0, 0, DateTimeKind.Utc);
        var revokedAt = createdAt.AddHours(1);
        var token = new RefreshToken(Guid.NewGuid(), Guid.NewGuid(), "hash-1", createdAt, createdAt.AddDays(7));

        token.Revoke(revokedAt, "   ");

        token.IsRevoked.Should().BeTrue();
        token.ReplacedByTokenHash.Should().BeNull();
    }
}
