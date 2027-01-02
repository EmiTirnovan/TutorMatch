namespace TutorMatch.Api.Features.Admin.GetOverview;

// DTOs and messages contain no business logic and are excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record AdminOverviewResponse(
    int TotalUsers,
    int ActiveUsers,
    int Students,
    int Tutors,
    int Admins,
    int SuspendedAccounts,
    int TotalSessions,
    int CompletedSessions,
    int OpenTutorReports,
    int OpenPlatformIssues);
