using TutorMatch.Api.Domain.Users;

namespace TutorMatch.Api.Features.Admin.Common;

// DTOs contain no business logic and are excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record AdminUserDto(
    Guid Id,
    string Email,
    string FullName,
    string Role,
    bool IsSuspended,
    string? SuspendedReason,
    DateTime? SuspendedAt,
    DateTime CreatedAt)
{
    public static AdminUserDto From(User user) => new(
        user.Id,
        user.Email,
        user.FullName,
        user.Role,
        user.IsSuspended,
        user.SuspendedReason,
        user.SuspendedAt,
        user.CreatedAt);
}
