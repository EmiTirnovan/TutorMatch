namespace TutorMatch.Api.Features.Admin.GetTutorReports;

// DTOs and messages contain no business logic and are excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record AdminTutorReportDto(
    Guid Id,
    Guid TutorId,
    string? TutorName,
    string? TutorEmail,
    string? TutorBio,
    decimal? TutorHourlyRate,
    bool TutorIsSuspended,
    Guid ReporterUserId,
    string? ReporterName,
    string? ReporterEmail,
    Guid? SessionId,
    string Reason,
    string Description,
    string Status,
    string? AdminNotes,
    DateTime CreatedAt,
    DateTime? ReviewedAt,
    Guid? ReviewedByAdminId);

// DTOs and messages contain no business logic and are excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record GetAdminTutorReportsResponse(
    IReadOnlyList<AdminTutorReportDto> Reports,
    int TotalCount,
    int Page,
    int PageSize);
