using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Auth.Logout;

public class LogoutCommandHandler : ICommandHandler<LogoutCommand, Result>
{
    private readonly IRefreshTokenRepository _refreshTokenRepository;
    private readonly IRefreshTokenGenerator _refreshTokenGenerator;
    private readonly TimeProvider _timeProvider;

    public LogoutCommandHandler(
        IRefreshTokenRepository refreshTokenRepository,
        IRefreshTokenGenerator refreshTokenGenerator,
        TimeProvider? timeProvider = null)
    {
        _refreshTokenRepository = refreshTokenRepository;
        _refreshTokenGenerator = refreshTokenGenerator;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public Task<Result> HandleAsync(LogoutCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (string.IsNullOrWhiteSpace(command.RefreshToken))
        {
            return Task.FromResult(Result.Failure(
                Error.Validation("Auth.InvalidRefreshToken", "Refresh token is required.")));
        }

        var tokenHash = _refreshTokenGenerator.HashToken(command.RefreshToken.Trim());
        var existingToken = _refreshTokenRepository.GetByTokenHash(tokenHash);

        if (existingToken is not null && !existingToken.IsRevoked)
        {
            existingToken.Revoke(_timeProvider.GetUtcNow().UtcDateTime);
            _refreshTokenRepository.Update(existingToken);
        }

        return Task.FromResult(Result.Success());
    }
}
