using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;

namespace TutorMatch.Api.Features.Admin.GetTutorReports;

// DTOs and messages contain no business logic and are excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record GetAdminTutorReportsQuery(string? Status = null, int Page = 1, int PageSize = 20) : IQuery<Result<GetAdminTutorReportsResponse>>;
