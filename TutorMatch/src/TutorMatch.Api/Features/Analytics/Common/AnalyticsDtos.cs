using TutorMatch.Api.Domain.Sessions;

namespace TutorMatch.Api.Features.Analytics.Common;

// DTOs and projection rows contain no business logic and are excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record StatusCountDto(string Status, int Count);

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record SessionTypeCountDto(string Type, int Count);

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record SubjectCountDto(string Subject, int Count);

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record RatingDistributionDto(int Stars, int Count);

/// <summary>
/// Flat projection of a session belonging to the current user, joined with the "other side"
/// of the session (tutor for a student, student for a tutor). Built server-side by EF Core.
/// </summary>
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record AnalyticsSessionRow(
    Guid SessionId,
    Guid PartnerId,
    string PartnerName,
    decimal HourlyRate,
    SessionStatus Status,
    SessionType Type,
    DateTime Start,
    DateTime End,
    string? Subject);

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record AnalyticsRatingRow(Guid SessionId, int Score);

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record PartnerStats(
    Guid PartnerId,
    string PartnerName,
    int SessionsCount,
    int CompletedCount,
    double TotalHours,
    DateTime? LastSessionAt,
    double? AverageRating);

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record TimeBucket(DateTime Start, DateTime End, string Label);
