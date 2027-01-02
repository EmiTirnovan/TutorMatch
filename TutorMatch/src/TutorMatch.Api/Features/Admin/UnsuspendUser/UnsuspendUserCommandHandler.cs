using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Admin.Common;

namespace TutorMatch.Api.Features.Admin.UnsuspendUser;

public class UnsuspendUserCommandHandler : ICommandHandler<UnsuspendUserCommand>
{
    private readonly IUserRepository _userRepository;
    private readonly AccountSuspensionService _suspensionService;

    public UnsuspendUserCommandHandler(
        IUserRepository userRepository,
        AccountSuspensionService suspensionService)
    {
        _userRepository = userRepository;
        _suspensionService = suspensionService;
    }

    public Task<Result> HandleAsync(UnsuspendUserCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var user = _userRepository.GetById(command.UserId);
        if (user is null)
        {
            return Task.FromResult(Result.Failure(
                Error.NotFound("Admin.UserNotFound", $"User with ID '{command.UserId}' was not found.")));
        }

        return Task.FromResult(_suspensionService.Unsuspend(user));
    }
}
