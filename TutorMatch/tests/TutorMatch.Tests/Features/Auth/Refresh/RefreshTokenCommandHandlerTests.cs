using FluentAssertions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Auth.Refresh;
using TutorMatch.Api.Infrastructure.Security;
using TutorMatch.Tests.Common.Fakes;
using Xunit;

namespace TutorMatch.Tests.Features.Auth.Refresh;

public class RefreshTokenCommandHandlerTests
{
    private readonly FakeRefreshTokenRepository _refreshTokenRepository = new();
    private readonly FakeUserRepository _userRepository = new();
    private readonly RefreshTokenGenerator _refreshTokenGenerator = new();
    private readonly FakeTimeProvider _timeProvider = new(new DateTimeOffset(2026, 12, 13, 12, 0, 0, TimeSpan.Zero));
    private readonly RefreshTokenService _refreshTokenService;
    private readonly JwtTokenGenerator _jwtTokenGenerator;
    private readonly RefreshTokenCommandHandler _handler;

    public RefreshTokenCommandHandlerTests()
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
            _refreshTokenRepository,
            _refreshTokenGenerator,
            jwtOptions,
            _timeProvider);
        _jwtTokenGenerator = new JwtTokenGenerator(jwtOptions, _timeProvider);
        _handler = new RefreshTokenCommandHandler(
            _refreshTokenRepository,
            _userRepository,
            _refreshTokenGenerator,
            _refreshTokenService,
            _jwtTokenGenerator,
            _timeProvider);
    }

    [Fact]
    public async Task Given_ValidActiveRefreshToken_When_Refreshing_Then_RotatesTokenAndReturnsNewJwt()
    {
        var user = new User(Guid.NewGuid(), "refresh@tutormatch.ro", "hash", "Refresh User", "Student");
        _userRepository.Add(user);
        var initial = _refreshTokenService.IssueToken(user.Id);
        _timeProvider.Advance(TimeSpan.FromMinutes(30));

        var result = await _handler.HandleAsync(new RefreshTokenCommand(initial.Token));

        result.IsSuccess.Should().BeTrue();
        result.Value.UserId.Should().Be(user.Id);
        result.Value.Email.Should().Be(user.Email);
        result.Value.FullName.Should().Be(user.FullName);
        result.Value.Role.Should().Be(user.Role);
        result.Value.Token.Should().NotBeNullOrWhiteSpace();
        result.Value.RefreshToken.Should().NotBeNullOrWhiteSpace();
        result.Value.RefreshToken.Should().NotBe(initial.Token);

        var oldEntity = _refreshTokenRepository.GetByTokenHash(initial.TokenHash);
        oldEntity.Should().NotBeNull();
        oldEntity!.IsRevoked.Should().BeTrue();
        oldEntity.RevokedAt.Should().Be(_timeProvider.GetUtcNow().UtcDateTime);
        oldEntity.ReplacedByTokenHash.Should().Be(_refreshTokenGenerator.HashToken(result.Value.RefreshToken));

        var newEntity = _refreshTokenRepository.GetByTokenHash(_refreshTokenGenerator.HashToken(result.Value.RefreshToken));
        newEntity.Should().NotBeNull();
        newEntity!.IsActive(_timeProvider.GetUtcNow().UtcDateTime).Should().BeTrue();
    }

    [Fact]
    public async Task Given_NullCommand_When_Refreshing_Then_ThrowsArgumentNullException()
    {
        var act = () => _handler.HandleAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Given_BlankRefreshToken_When_Refreshing_Then_ReturnsValidationError(string token)
    {
        var result = await _handler.HandleAsync(new RefreshTokenCommand(token));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Auth.InvalidRefreshToken");
    }

    [Fact]
    public async Task Given_UnknownRefreshToken_When_Refreshing_Then_ReturnsUnauthorizedError()
    {
        var result = await _handler.HandleAsync(new RefreshTokenCommand("unknown-refresh-token"));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
        result.Error.Code.Should().Be("Auth.InvalidRefreshToken");
    }

    [Fact]
    public async Task Given_ExpiredRefreshToken_When_Refreshing_Then_ReturnsUnauthorizedExpiredError()
    {
        var user = new User(Guid.NewGuid(), "expired@tutormatch.ro", "hash", "Expired User", "Student");
        _userRepository.Add(user);
        var issued = _refreshTokenService.IssueToken(user.Id);
        _timeProvider.Advance(TimeSpan.FromDays(7).Add(TimeSpan.FromSeconds(1)));

        var result = await _handler.HandleAsync(new RefreshTokenCommand(issued.Token));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
        result.Error.Code.Should().Be("Auth.RefreshTokenExpired");
    }

    [Fact]
    public async Task Given_RevokedRefreshToken_When_Reused_Then_ReturnsUnauthorizedAndRevokesAllUserTokens()
    {
        var user = new User(Guid.NewGuid(), "reused@tutormatch.ro", "hash", "Reused User", "Student");
        _userRepository.Add(user);
        var first = _refreshTokenService.IssueToken(user.Id);
        var rotationResult = await _handler.HandleAsync(new RefreshTokenCommand(first.Token));
        rotationResult.IsSuccess.Should().BeTrue();
        var secondTokenHash = _refreshTokenGenerator.HashToken(rotationResult.Value.RefreshToken);

        var replayResult = await _handler.HandleAsync(new RefreshTokenCommand(first.Token));

        replayResult.IsFailure.Should().BeTrue();
        replayResult.Error.Type.Should().Be(ErrorType.Unauthorized);
        replayResult.Error.Code.Should().Be("Auth.RefreshTokenRevoked");
        _refreshTokenRepository.GetByTokenHash(secondTokenHash)!.IsRevoked.Should().BeTrue();
    }

    [Fact]
    public async Task Given_RefreshTokenForDeletedUser_When_Refreshing_Then_ReturnsUnauthorizedAndRevokesUserTokens()
    {
        var missingUserId = Guid.NewGuid();
        var issued = _refreshTokenService.IssueToken(missingUserId);

        var result = await _handler.HandleAsync(new RefreshTokenCommand(issued.Token));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Unauthorized);
        result.Error.Code.Should().Be("Auth.InvalidRefreshToken");
        _refreshTokenRepository.GetByTokenHash(issued.TokenHash)!.IsRevoked.Should().BeTrue();
    }
}
