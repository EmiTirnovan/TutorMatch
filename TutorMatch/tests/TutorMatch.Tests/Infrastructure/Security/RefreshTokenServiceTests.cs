using FluentAssertions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using TutorMatch.Api.Infrastructure.Security;
using TutorMatch.Tests.Common.Fakes;
using Xunit;

namespace TutorMatch.Tests.Infrastructure.Security;

public class RefreshTokenServiceTests
{
    private readonly FakeRefreshTokenRepository _repository = new();
    private readonly RefreshTokenGenerator _generator = new();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 13, 10, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Given_ValidUserId_When_IssuingToken_Then_PersistsHashedTokenWithConfiguredExpiration()
    {
        var options = Options.Create(new JwtOptions { RefreshTokenExpirationDays = 14 });
        var service = new RefreshTokenService(_repository, _generator, options, _timeProvider);
        var userId = Guid.NewGuid();

        var issued = service.IssueToken(userId);

        issued.Token.Should().NotBeNullOrWhiteSpace();
        issued.TokenHash.Should().Be(_generator.HashToken(issued.Token));
        issued.ExpiresAt.Should().Be(_timeProvider.GetUtcNow().UtcDateTime.AddDays(14));

        var persisted = _repository.GetByTokenHash(issued.TokenHash);
        persisted.Should().NotBeNull();
        persisted!.UserId.Should().Be(userId);
        persisted.TokenHash.Should().NotBe(issued.Token);
        persisted.ExpiresAt.Should().Be(issued.ExpiresAt);
    }

    [Fact]
    public void Given_NonPositiveExpirationDays_When_IssuingToken_Then_FallsBackToDefaultExpiration()
    {
        var options = Options.Create(new JwtOptions { RefreshTokenExpirationDays = 0 });
        var service = new RefreshTokenService(_repository, _generator, options, _timeProvider);
        var userId = Guid.NewGuid();

        var issued = service.IssueToken(userId);

        issued.ExpiresAt.Should().Be(
            _timeProvider.GetUtcNow().UtcDateTime.AddDays(JwtOptions.DefaultRefreshTokenExpirationDays));
    }

    [Fact]
    public void Given_EmptyUserId_When_IssuingToken_Then_ThrowsArgumentException()
    {
        var options = Options.Create(new JwtOptions());
        var service = new RefreshTokenService(_repository, _generator, options, _timeProvider);

        var act = () => service.IssueToken(Guid.Empty);

        act.Should().Throw<ArgumentException>().WithParameterName("userId");
    }
}
