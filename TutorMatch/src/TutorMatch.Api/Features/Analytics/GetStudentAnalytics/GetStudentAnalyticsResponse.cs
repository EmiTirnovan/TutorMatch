using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Features.Analytics.Common;

namespace TutorMatch.Api.Features.Analytics.GetStudentAnalytics;

// DTOs and messages contain no business logic and are excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record GetStudentAnalyticsQuery(Guid StudentId, string? Period) : IQuery<Result<StudentAnalyticsResponse>>;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record StudentAnalyticsResponse(
    string Period,
    string Granularity,
    StudentKpisDto Kpis,
    List<StudentSessionsOverTimeDto> SessionsOverTime,
    List<StatusCountDto> ByStatus,
    List<SessionTypeCountDto> BySessionType,
    List<SubjectCountDto> TopSubjects,
    List<TopTutorDto> TopTutors);

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record StudentKpisDto(
    int TotalSessions,
    int CompletedSessions,
    int UpcomingSessions,
    int CancelledSessions,
    int LateCancelledSessions,
    double TotalHoursLearned,
    decimal EstimatedTotalSpent,
    int UniqueTutorsCount,
    double? AverageRatingGiven);

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record StudentSessionsOverTimeDto(
    DateTime PeriodStart,
    string Label,
    int SessionsCount,
    int CompletedCount,
    double Hours);

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record TopTutorDto(
    Guid TutorId,
    string TutorName,
    int SessionsCount,
    int CompletedCount,
    double TotalHours,
    DateTime? LastSessionAt,
    double? AverageRatingGiven);
