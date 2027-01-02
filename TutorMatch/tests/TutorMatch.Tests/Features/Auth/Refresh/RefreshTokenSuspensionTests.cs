using FluentAssertions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Auth;
using TutorMatch.Api.Features.Auth.Refresh;
using TutorMatch.Api.Infrastructure.Security;
using TutorMatch.Tests.Common.Fakes;
using Xunit;

namespace TutorMatch.Tests.Features.Auth.Refresh;

public class RefreshTokenSuspensionTests
{
    private readonly FakeRefreshTokenRepository _refreshTokenRepository = new();
    private readonly FakeUserRepository _userRepository = new();
    private readonly RefreshTokenGenerator _refreshTokenGenerator = new();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero));
    private readonly RefreshTokenService _refreshTokenService;
    private readonly RefreshTokenCommandHandler _handler;

    public RefreshTokenSuspensionTests()
    {
        var jwtOptions = Options.Create(new JwtOptions
        {
            SecretKey = "TestSecretKeyThatIsAtLeast32BytesLongForSecurity!",
            Issuer = "TestIssuer",
            Audience = "TestAudience",
            ExpirationMinutes = 60,
            RefreshTokenExpirationDays = 7
        });

        _refreshTokenService = new RefreshTokenService(
            _refreshTokenRepository, _refreshTokenGenerator, jwtOptions, _timeProvider);
        _handler = new RefreshTokenCommandHandler(
            _refreshTokenRepository,
            _userRepository,
            _refreshTokenGenerator,
            _refreshTokenService,
            new JwtTokenGenerator(jwtOptions, _timeProvider),
            _timeProvider);
    }

    [Fact]
    public async Task Given_SuspendedUserWithActiveRefreshToken_When_Refreshing_Then_ReturnsForbiddenAndRevokesAllTokens()
    {
        var user = new User(Guid.NewGuid(), "r@tutormatch.ro", "hash", "Refresh User", "Student");
        _userRepository.Add(user);
        var first = _refreshTokenService.IssueToken(user.Id);
        var other = _refreshTokenService.IssueToken(user.Id);
        user.Suspend("Abuse", _timeProvider.GetUtcNow().UtcDateTime);

        var result = await _handler.HandleAsync(new RefreshTokenCommand(first.Token));

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(AuthErrors.AccountSuspendedCode);
        _refreshTokenRepository.GetByUserId(user.Id).Should().OnlyContain(t => t.IsRevoked);
        _refreshTokenRepository.GetByTokenHash(other.TokenHash)!.IsRevoked.Should().BeTrue();
    }

    [Fact]
    public async Task Given_SuspendedUserWhoseTokensWereAlreadyRevoked_When_Refreshing_Then_StillReturnsForbiddenNotUnauthorized()
    {
        var user = new User(Guid.NewGuid(), "r@tutormatch.ro", "hash", "Refresh User", "Student");
        _userRepository.Add(user);
        var issued = _refreshTokenService.IssueToken(user.Id);
        var now = _timeProvider.GetUtcNow().UtcDateTime;
        user.Suspend("Abuse", now);
        _refreshTokenRepository.RevokeAllForUser(user.Id, now);

        var result = await _handler.HandleAsync(new RefreshTokenCommand(issued.Token));

        result.Error.Type.Should().Be(ErrorType.Forbidden);
        result.Error.Code.Should().Be(AuthErrors.AccountSuspendedCode);
    }

    [Fact]
    public async Task Given_UnknownRefreshToken_When_Refreshing_Then_DoesNotRevealSuspensionAndReturnsUnauthorized()
    {
        var result = await _handler.HandleAsync(new RefreshTokenCommand("not-a-real-token"));

        result.Error.Type.Should().Be(ErrorType.Unauthorized);
    }

    [Fact]
    public async Task Given_SuspendedUser_When_Refreshing_Then_DoesNotIssueReplacementToken()
    {
        var user = new User(Guid.NewGuid(), "r@tutormatch.ro", "hash", "Refresh User", "Student");
        _userRepository.Add(user);
        var issued = _refreshTokenService.IssueToken(user.Id);
        user.Suspend("Abuse", _timeProvider.GetUtcNow().UtcDateTime);

        await _handler.HandleAsync(new RefreshTokenCommand(issued.Token));

        _refreshTokenRepository.GetByUserId(user.Id).Should().HaveCount(1);
    }
}
