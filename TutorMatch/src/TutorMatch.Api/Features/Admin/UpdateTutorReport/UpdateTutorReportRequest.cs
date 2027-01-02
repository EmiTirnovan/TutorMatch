namespace TutorMatch.Api.Features.Admin.UpdateTutorReport;

// DTOs and messages contain no business logic and are excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record UpdateTutorReportRequest(string? Status, string? AdminNotes, bool SuspendTutor = false);
