using TutorMatch.Api.Features.Admin.Common;

namespace TutorMatch.Api.Features.Admin.GetUsers;

// DTOs and messages contain no business logic and are excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record GetAdminUsersResponse(
    IReadOnlyList<AdminUserDto> Users,
    int TotalCount,
    int Page,
    int PageSize);
