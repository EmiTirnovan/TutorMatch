namespace TutorMatch.Api.Features.Admin.UpdateTutorReport;

// DTOs and messages contain no business logic and are excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record UpdateTutorReportResponse(
    Guid Id,
    string Status,
    string? AdminNotes,
    DateTime? ReviewedAt,
    Guid? ReviewedByAdminId,
    bool TutorSuspended);
