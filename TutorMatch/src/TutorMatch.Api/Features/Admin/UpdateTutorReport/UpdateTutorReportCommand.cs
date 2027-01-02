using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;

namespace TutorMatch.Api.Features.Admin.UpdateTutorReport;

// DTOs and messages contain no business logic and are excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record UpdateTutorReportCommand(
    Guid AdminId,
    Guid ReportId,
    string? Status,
    string? AdminNotes,
    bool SuspendTutor) : ICommand<Result<UpdateTutorReportResponse>>;
