using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Admin.Common;

namespace TutorMatch.Api.Features.Admin.SuspendUser;

public class SuspendUserCommandHandler : ICommandHandler<SuspendUserCommand>
{
    private readonly IUserRepository _userRepository;
    private readonly AccountSuspensionService _suspensionService;
    private readonly TimeProvider _timeProvider;

    public SuspendUserCommandHandler(
        IUserRepository userRepository,
        AccountSuspensionService suspensionService,
        TimeProvider timeProvider)
    {
        _userRepository = userRepository;
        _suspensionService = suspensionService;
        _timeProvider = timeProvider;
    }

    public Task<Result> HandleAsync(SuspendUserCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        if (command.UserId == command.AdminId)
        {
            return Task.FromResult(Result.Failure(
                Error.Validation("Admin.CannotSuspendSelf", "Administrators cannot suspend their own account.")));
        }

        var user = _userRepository.GetById(command.UserId);
        if (user is null)
        {
            return Task.FromResult(Result.Failure(
                Error.NotFound("Admin.UserNotFound", $"User with ID '{command.UserId}' was not found.")));
        }

        if (UserRoles.IsAdmin(user.Role))
        {
            return Task.FromResult(Result.Failure(
                Error.Validation("Admin.CannotSuspendAdmin", "Administrator accounts cannot be suspended.")));
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        return Task.FromResult(_suspensionService.Suspend(user, command.Reason ?? string.Empty, now));
    }
}
