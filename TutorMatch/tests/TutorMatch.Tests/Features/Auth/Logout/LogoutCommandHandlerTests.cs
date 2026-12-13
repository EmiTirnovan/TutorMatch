using FluentAssertions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Features.Auth.Logout;
using TutorMatch.Api.Infrastructure.Security;
using TutorMatch.Tests.Common.Fakes;
using Xunit;

namespace TutorMatch.Tests.Features.Auth.Logout;

public class LogoutCommandHandlerTests
{
    private readonly FakeRefreshTokenRepository _refreshTokenRepository = new();
    private readonly RefreshTokenGenerator _refreshTokenGenerator = new();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero));
    private readonly RefreshTokenService _refreshTokenService;
    private readonly LogoutCommandHandler _handler;

    public LogoutCommandHandlerTests()
    {
        var jwtOptions = Options.Create(new JwtOptions());
        _refreshTokenService = new RefreshTokenService(
            _refreshTokenRepository,
            _refreshTokenGenerator,
            jwtOptions,
            _timeProvider);
        _handler = new LogoutCommandHandler(
            _refreshTokenRepository,
            _refreshTokenGenerator,
            _timeProvider);
    }

    [Fact]
    public async Task Given_ActiveRefreshToken_When_LoggingOut_Then_RevokesTokenAndReturnsSuccess()
    {
        var issued = _refreshTokenService.IssueToken(Guid.NewGuid());
        _timeProvider.Advance(TimeSpan.FromMinutes(15));

        var result = await _handler.HandleAsync(new LogoutCommand(issued.Token));

        result.IsSuccess.Should().BeTrue();
        var persisted = _refreshTokenRepository.GetByTokenHash(issued.TokenHash);
        persisted.Should().NotBeNull();
        persisted!.IsRevoked.Should().BeTrue();
        persisted.RevokedAt.Should().Be(_timeProvider.GetUtcNow().UtcDateTime);
    }

    [Fact]
    public async Task Given_AlreadyRevokedRefreshToken_When_LoggingOut_Then_ReturnsSuccessWithoutChangingRevokedAt()
    {
        var issued = _refreshTokenService.IssueToken(Guid.NewGuid());
        var firstRevokeTime = _timeProvider.GetUtcNow().UtcDateTime.AddMinutes(5);
        _timeProvider.Advance(TimeSpan.FromMinutes(5));
        await _handler.HandleAsync(new LogoutCommand(issued.Token));
        _timeProvider.Advance(TimeSpan.FromMinutes(20));

        var result = await _handler.HandleAsync(new LogoutCommand(issued.Token));

        result.IsSuccess.Should().BeTrue();
        _refreshTokenRepository.GetByTokenHash(issued.TokenHash)!.RevokedAt.Should().Be(firstRevokeTime);
    }

    [Fact]
    public async Task Given_UnknownRefreshToken_When_LoggingOut_Then_ReturnsSuccessIdempotently()
    {
        var result = await _handler.HandleAsync(new LogoutCommand("nonexistent-token"));

        result.IsSuccess.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Given_BlankRefreshToken_When_LoggingOut_Then_ReturnsValidationFailure(string token)
    {
        var result = await _handler.HandleAsync(new LogoutCommand(token));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.InvalidRefreshToken");
    }

    [Fact]
    public async Task Given_NullCommand_When_LoggingOut_Then_ThrowsArgumentNullException()
    {
        var act = () => _handler.HandleAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
