using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Users;

namespace TutorMatch.Api.Features.Admin.Common;

/// <summary>
/// Single place that suspends an account: applies the domain rule, persists it and revokes every
/// refresh token so the user cannot mint new access tokens. Shared by manual suspension and report moderation.
/// </summary>
public class AccountSuspensionService
{
    private readonly IUserRepository _userRepository;
    private readonly IRefreshTokenRepository _refreshTokenRepository;

    public AccountSuspensionService(
        IUserRepository userRepository,
        IRefreshTokenRepository refreshTokenRepository)
    {
        _userRepository = userRepository;
        _refreshTokenRepository = refreshTokenRepository;
    }

    public Result Suspend(User user, string reason, DateTime now)
    {
        ArgumentNullException.ThrowIfNull(user);

        try
        {
            user.Suspend(reason, now);
        }
        catch (ArgumentException ex)
        {
            return Result.Failure(Error.Validation("Admin.InvalidSuspensionReason", ex.Message));
        }
        catch (InvalidOperationException)
        {
            return Result.Failure(Error.Conflict("Admin.UserAlreadySuspended", "The account is already suspended."));
        }

        // Suspend first: even if revocation fails, the refresh handler rejects suspended accounts.
        _userRepository.Update(user);
        _refreshTokenRepository.RevokeAllForUser(user.Id, now);
        return Result.Success();
    }

    public Result Unsuspend(User user)
    {
        ArgumentNullException.ThrowIfNull(user);

        try
        {
            user.Unsuspend();
        }
        catch (InvalidOperationException)
        {
            return Result.Failure(Error.Conflict("Admin.UserNotSuspended", "The account is not suspended."));
        }

        _userRepository.Update(user);
        return Result.Success();
    }
}
