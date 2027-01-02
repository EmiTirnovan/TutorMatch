using TutorMatch.Api.Common.Cqrs;

namespace TutorMatch.Api.Features.Admin.UnsuspendUser;

// DTOs and messages contain no business logic and are excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record UnsuspendUserCommand(Guid UserId) : ICommand;
