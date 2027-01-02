using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;

namespace TutorMatch.Api.Features.Admin.GetUsers;

// DTOs and messages contain no business logic and are excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record GetAdminUsersQuery(
    string? Search = null,
    string? Role = null,
    string? Status = null,
    int Page = 1,
    int PageSize = 20) : IQuery<Result<GetAdminUsersResponse>>;
