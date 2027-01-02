namespace TutorMatch.Api.Features.Admin.SuspendUser;

// DTOs and messages contain no business logic and are excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record SuspendUserRequest(string? Reason);
