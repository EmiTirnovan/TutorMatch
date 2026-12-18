using System.Globalization;
using TutorMatch.Api.Domain.Sessions;

namespace TutorMatch.Api.Features.Analytics.Common;

/// <summary>
/// Pure aggregation helpers shared by the student and tutor analytics handlers.
/// They operate on rows already filtered by the database for the current user and period.
/// </summary>
public static class AnalyticsAggregator
{
    public const int TopSubjectsLimit = 5;

    public static double Hours(AnalyticsSessionRow row) => (row.End - row.Start).TotalHours;

    public static bool IsCompleted(AnalyticsSessionRow row) => row.Status == SessionStatus.Completed;

    public static bool IsUpcoming(AnalyticsSessionRow row, DateTime nowUtc) =>
        row.Status == SessionStatus.Booked && row.Start > nowUtc;

    public static double CompletedHours(IEnumerable<AnalyticsSessionRow> rows) =>
        Round(rows.Where(IsCompleted).Sum(Hours));

    public static decimal CompletedValue(IEnumerable<AnalyticsSessionRow> rows) =>
        Math.Round(rows.Where(IsCompleted).Sum(r => (decimal)Hours(r) * r.HourlyRate), 2);

    public static int Count(IEnumerable<AnalyticsSessionRow> rows, SessionStatus status) =>
        rows.Count(r => r.Status == status);

    public static List<StatusCountDto> ByStatus(IReadOnlyCollection<AnalyticsSessionRow> rows) =>
        Enum.GetValues<SessionStatus>()
            .Select(status => new StatusCountDto(status.ToString(), Count(rows, status)))
            .ToList();

    public static List<SessionTypeCountDto> BySessionType(IReadOnlyCollection<AnalyticsSessionRow> rows) =>
        Enum.GetValues<SessionType>()
            .Select(type => new SessionTypeCountDto(type.ToString(), rows.Count(r => r.Type == type)))
            .ToList();

    public static List<SubjectCountDto> TopSubjects(IEnumerable<AnalyticsSessionRow> rows, int limit = TopSubjectsLimit) =>
        rows.Where(r => !string.IsNullOrWhiteSpace(r.Subject))
            .GroupBy(r => r.Subject!.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new SubjectCountDto(g.First().Subject!.Trim(), g.Count()))
            .OrderByDescending(s => s.Count)
            .ThenBy(s => s.Subject, StringComparer.OrdinalIgnoreCase)
            .Take(limit)
            .ToList();

    public static List<RatingDistributionDto> RatingDistribution(IReadOnlyCollection<AnalyticsRatingRow> ratings) =>
        Enumerable.Range(1, 5)
            .Select(stars => new RatingDistributionDto(stars, ratings.Count(r => r.Score == stars)))
            .ToList();

    public static double? AverageScore(IReadOnlyCollection<AnalyticsRatingRow> ratings) =>
        ratings.Count == 0 ? null : Round(ratings.Average(r => r.Score));

    /// <summary>
    /// Completed sessions divided by sessions that are no longer upcoming (completed, cancelled,
    /// late-cancelled or past booked sessions never marked as completed).
    /// </summary>
    public static double CompletionRatePercent(IReadOnlyCollection<AnalyticsSessionRow> rows, DateTime nowUtc)
    {
        var resolved = rows.Count(r => !IsUpcoming(r, nowUtc));
        if (resolved == 0)
        {
            return 0;
        }

        return Round(rows.Count(IsCompleted) * 100.0 / resolved);
    }

    /// <summary>Partners (tutors or students) ordered by number of sessions, then completed sessions, then name.</summary>
    public static List<PartnerStats> Partners(
        IReadOnlyCollection<AnalyticsSessionRow> rows,
        IReadOnlyCollection<AnalyticsRatingRow> ratings,
        DateTime nowUtc)
    {
        var scoreBySession = ratings
            .GroupBy(r => r.SessionId)
            .ToDictionary(g => g.Key, g => g.First().Score);

        return rows
            .GroupBy(r => r.PartnerId)
            .Select(g => BuildPartner(g.ToList(), scoreBySession, nowUtc))
            .OrderByDescending(p => p.SessionsCount)
            .ThenByDescending(p => p.CompletedCount)
            .ThenBy(p => p.PartnerName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static PartnerStats BuildPartner(
        IReadOnlyList<AnalyticsSessionRow> sessions,
        IReadOnlyDictionary<Guid, int> scoreBySession,
        DateTime nowUtc)
    {
        var scores = sessions
            .Where(s => scoreBySession.ContainsKey(s.SessionId))
            .Select(s => scoreBySession[s.SessionId])
            .ToList();

        var pastStarts = sessions.Where(s => s.Start <= nowUtc).Select(s => s.Start).ToList();

        return new PartnerStats(
            sessions[0].PartnerId,
            sessions[0].PartnerName,
            sessions.Count,
            sessions.Count(IsCompleted),
            CompletedHours(sessions),
            pastStarts.Count == 0 ? null : pastStarts.Max(),
            scores.Count == 0 ? null : Round(scores.Average()));
    }

    /// <summary>
    /// Contiguous buckets covering [from, now]. For "all" the window starts at the first session.
    /// </summary>
    public static List<TimeBucket> BuildBuckets(
        AnalyticsPeriod period,
        IReadOnlyCollection<AnalyticsSessionRow> rows,
        DateTime nowUtc)
    {
        var from = period.FromUtc ?? EarliestStart(rows, nowUtc);
        var buckets = new List<TimeBucket>();
        var cursor = BucketStart(from, period.Granularity);

        while (cursor <= nowUtc)
        {
            var next = period.Granularity == AnalyticsGranularity.Week ? cursor.AddDays(7) : cursor.AddMonths(1);
            buckets.Add(new TimeBucket(cursor, next, Label(cursor, period.Granularity)));
            cursor = next;
        }

        return buckets;
    }

    /// <summary>Past sessions whose start falls inside the bucket.</summary>
    public static List<AnalyticsSessionRow> InBucket(
        IEnumerable<AnalyticsSessionRow> rows,
        TimeBucket bucket,
        DateTime nowUtc) =>
        rows.Where(r => r.Start >= bucket.Start && r.Start < bucket.End && r.Start <= nowUtc).ToList();

    public static DateTime BucketStart(DateTime value, AnalyticsGranularity granularity)
    {
        var date = DateTime.SpecifyKind(value.Date, DateTimeKind.Utc);
        if (granularity == AnalyticsGranularity.Month)
        {
            return new DateTime(date.Year, date.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        }

        // ISO weeks start on Monday.
        var offset = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-offset);
    }

    public static double Round(double value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static DateTime EarliestStart(IReadOnlyCollection<AnalyticsSessionRow> rows, DateTime nowUtc)
    {
        if (rows.Count == 0)
        {
            return nowUtc;
        }

        var earliest = rows.Min(r => r.Start);
        return earliest < nowUtc ? earliest : nowUtc;
    }

    private static string Label(DateTime bucketStart, AnalyticsGranularity granularity) =>
        granularity == AnalyticsGranularity.Week
            ? bucketStart.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : bucketStart.ToString("yyyy-MM", CultureInfo.InvariantCulture);
}
