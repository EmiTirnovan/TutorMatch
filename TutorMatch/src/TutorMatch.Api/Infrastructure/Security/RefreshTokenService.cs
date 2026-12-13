using Microsoft.Extensions.Options;
using TutorMatch.Api.Domain.Users;

namespace TutorMatch.Api.Infrastructure.Security;

public class RefreshTokenService : IRefreshTokenService
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IRefreshTokenGenerator _refreshTokenGenerator;
    private readonly JwtOptions _jwtOptions;
    private readonly TimeProvider _timeProvider;

    public RefreshTokenService(
        IRefreshTokenRepository refreshTokenRepository,
        IRefreshTokenGenerator refreshTokenGenerator,
        IOptions<JwtOptions> jwtOptions,
        TimeProvider? timeProvider = null)
    {
        _refreshTokenRepository = refreshTokenRepository;
        _refreshTokenGenerator = refreshTokenGenerator;
        _jwtOptions = jwtOptions.Value;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public IssuedRefreshToken IssueToken(Guid userId)
    {
        if (userId == Guid.Empty)
        {
            throw new ArgumentException("User ID cannot be empty.", nameof(userId));
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var expirationDays = _jwtOptions.RefreshTokenExpirationDays > 0
            ? _jwtOptions.RefreshTokenExpirationDays
            : JwtOptions.DefaultRefreshTokenExpirationDays;
        var expiresAt = now.AddDays(expirationDays);

        var rawToken = _refreshTokenGenerator.GenerateToken();
        var tokenHash = _refreshTokenGenerator.HashToken(rawToken);
        var refreshToken = new RefreshToken(Guid.NewGuid(), userId, tokenHash, now, expiresAt);

        _refreshTokenRepository.Add(refreshToken);

        return new IssuedRefreshToken(rawToken, tokenHash, expiresAt);
    }
}
