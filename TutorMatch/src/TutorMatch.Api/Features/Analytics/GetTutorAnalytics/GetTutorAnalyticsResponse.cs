using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Features.Analytics.Common;

namespace TutorMatch.Api.Features.Analytics.GetTutorAnalytics;

// DTOs and messages contain no business logic and are excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record GetTutorAnalyticsQuery(Guid TutorId, string? Period) : IQuery<Result<TutorAnalyticsResponse>>;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record TutorAnalyticsResponse(
    string Period,
    string Granularity,
    TutorKpisDto Kpis,
    List<TutorSessionsAndEarningsDto> SessionsAndEarningsOverTime,
    List<StatusCountDto> ByStatus,
    List<SessionTypeCountDto> BySessionType,
    List<RatingDistributionDto> RatingDistribution,
    List<TopStudentDto> TopStudents);

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record TutorKpisDto(
    int TotalSessions,
    int CompletedSessions,
    int UpcomingSessions,
    int CancelledSessions,
    int LateCancelledSessions,
    double CompletionRatePercent,
    double TotalHoursTaught,
    decimal EstimatedEarnings,
    decimal TotalDonationsReceived,
    int UniqueStudentsCount,
    double? AverageRating,
    int RatingsCount);

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record TutorSessionsAndEarningsDto(
    DateTime PeriodStart,
    string Label,
    int CompletedSessions,
    double HoursTaught,
    decimal EstimatedEarnings);

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record TopStudentDto(
    Guid StudentId,
    string StudentName,
    int SessionsCount,
    int CompletedCount,
    double TotalHours,
    DateTime? LastSessionAt);
