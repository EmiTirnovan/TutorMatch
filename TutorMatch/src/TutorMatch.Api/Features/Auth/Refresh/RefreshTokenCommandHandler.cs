using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Auth.Refresh;

public class RefreshTokenCommandHandler : ICommandHandler<RefreshTokenCommand, Result<AuthResponse>>
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenGenerator _refreshTokenGenerator;
    private readonly IRefreshTokenService _refreshTokenService;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;
    private readonly TimeProvider _timeProvider;

    public RefreshTokenCommandHandler(
        IRefreshTokenRepository refreshTokenRepository,
        IUserRepository userRepository,
        IRefreshTokenGenerator refreshTokenGenerator,
        IRefreshTokenService refreshTokenService,
        IJwtTokenGenerator jwtTokenGenerator,
        TimeProvider? timeProvider = null)
    {
        _refreshTokenRepository = refreshTokenRepository;
        _userRepository = userRepository;
        _refreshTokenGenerator = refreshTokenGenerator;
        _refreshTokenService = refreshTokenService;
        _jwtTokenGenerator = jwtTokenGenerator;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Task<Result<AuthResponse>> HandleAsync(RefreshTokenCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            return Task.FromResult(Result<AuthResponse>.Failure(
                Error.Validation("Auth.InvalidRefreshToken", "Refresh token is required.")));
        }

        var tokenHash = _refreshTokenGenerator.HashToken(command.RefreshToken.Trim());
        var existingToken = _refreshTokenRepository.GetByTokenHash(tokenHash);
        if (existingToken is null)
        {
            return Task.FromResult(Result<AuthResponse>.Failure(
                Error.Unauthorized("Auth.InvalidRefreshToken", "Refresh token is invalid or has expired.")));
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;

        // Suspension is reported before revocation: suspending an account revokes its tokens, and the client
        // must still be able to tell a suspended account apart from an expired session.
        var user = _userRepository.GetById(existingToken.UserId);
        if (user is { IsSuspended: true })
        {
            _refreshTokenRepository.RevokeAllForUser(user.Id, now);
            return Task.FromResult(Result<AuthResponse>.Failure(AuthErrors.AccountSuspended()));
        }

        if (existingToken.IsRevoked)
        {
            // Reuse of a revoked token may indicate token theft; revoke all active tokens for this user.
            _refreshTokenRepository.RevokeAllForUser(existingToken.UserId, now);
            return Task.FromResult(Result<AuthResponse>.Failure(
                Error.Unauthorized("Auth.RefreshTokenRevoked", "Refresh token has been revoked.")));
        }

        if (existingToken.IsExpired(now))
        {
            return Task.FromResult(Result<AuthResponse>.Failure(
                Error.Unauthorized("Auth.RefreshTokenExpired", "Refresh token has expired.")));
        }

        if (user is null)
        {
            _refreshTokenRepository.RevokeAllForUser(existingToken.UserId, now);
            return Task.FromResult(Result<AuthResponse>.Failure(
                Error.Unauthorized("Auth.InvalidRefreshToken", "Associated user account no longer exists.")));
        }

        var replacement = _refreshTokenService.IssueToken(user.Id);
        existingToken.Revoke(now, replacement.TokenHash);
        _refreshTokenRepository.Update(existingToken);

        var accessToken = _jwtTokenGenerator.GenerateToken(user);
        var response = new AuthResponse(
            accessToken,
            user.Id,
            user.Email,
            user.FullName,
            user.Role,
            replacement.Token);

        return Task.FromResult(Result<AuthResponse>.Success(response));
    }
}
