using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Features.Analytics.Common;
using TutorMatch.Api.Infrastructure.Persistence;

namespace TutorMatch.Api.Features.Analytics.GetTutorAnalytics;

/// <summary>
/// Aggregates the analytics dashboard for the authenticated tutor. Only the tutor's own
/// sessions in the requested period are read (AsNoTracking, filtered in SQL), never the full table.
/// Estimated earnings use the tutor's current HourlyRate for completed hours.
/// </summary>
public class GetTutorAnalyticsQueryHandler : IQueryHandler<GetTutorAnalyticsQuery, Result<TutorAnalyticsResponse>>
{
    // There is no TutorDonations store yet; the KPI is exposed so the UI contract is stable.
    private const decimal DonationsNotTracked = 0m;

    private readonly TutorMatchDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    public GetTutorAnalyticsQueryHandler(TutorMatchDbContext dbContext, TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
    }

    public async Task<Result<TutorAnalyticsResponse>> HandleAsync(
        GetTutorAnalyticsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.TutorId == Guid.Empty)
        {
            return Result<TutorAnalyticsResponse>.Failure(
                Error.Validation("Analytics.Validation", "TutorId cannot be empty."));
        }

        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        if (!AnalyticsPeriod.TryParse(query.Period, nowUtc, out var period))
        {
            return Result<TutorAnalyticsResponse>.Failure(Error.Validation(
                "Analytics.Validation",
                $"Invalid period '{query.Period}'. Allowed values are {AnalyticsPeriod.AllowedValues}."));
        }

        var hourlyRate = await _dbContext.Tutors.AsNoTracking()
            .Where(t => t.Id == query.TutorId)
            .Select(t => (decimal?)t.HourlyRate)
            .FirstOrDefaultAsync(cancellationToken);

        if (hourlyRate is null)
        {
            return Result<TutorAnalyticsResponse>.Failure(
                Error.NotFound("Analytics.TutorNotFound", "Tutor profile was not found."));
        }

        var sessions = FilteredSessions(query.TutorId, period);
        var rows = await LoadRowsAsync(sessions, hourlyRate.Value, cancellationToken);
        var ratings = await LoadRatingsAsync(query.TutorId, sessions, cancellationToken);

        return Result<TutorAnalyticsResponse>.Success(BuildResponse(period, rows, ratings, nowUtc));
    }

    private IQueryable<Session> FilteredSessions(Guid tutorId, AnalyticsPeriod period)
    {
        var sessions = _dbContext.Sessions.AsNoTracking().Where(s => s.TutorId == tutorId);
        if (period.FromUtc.HasValue)
        {
            var from = period.FromUtc.Value;
            sessions = sessions.Where(s => s.Interval.Start >= from);
        }

        return sessions;
    }

    private async Task<List<AnalyticsSessionRow>> LoadRowsAsync(
        IQueryable<Session> sessions,
        decimal hourlyRate,
        CancellationToken ct)
    {
        var rows = await (
                from s in sessions
                join st in _dbContext.Students.AsNoTracking() on s.StudentId equals st.Id
                select new { s.Id, StudentId = st.Id, st.Name, s.Status, s.Type, s.Interval.Start, s.Interval.End, s.Subject })
            .ToListAsync(ct);

        return rows
            .Select(r => new AnalyticsSessionRow(
                r.Id, r.StudentId, r.Name, hourlyRate, r.Status, r.Type, r.Start, r.End, r.Subject))
            .ToList();
    }

    private Task<List<AnalyticsRatingRow>> LoadRatingsAsync(Guid tutorId, IQueryable<Session> sessions, CancellationToken ct) =>
        (from r in _dbContext.Ratings.AsNoTracking()
         where r.TutorId == tutorId
         join s in sessions on r.SessionId equals s.Id
         select new AnalyticsRatingRow(r.SessionId, r.Score))
        .ToListAsync(ct);

    private static TutorAnalyticsResponse BuildResponse(
        AnalyticsPeriod period,
        List<AnalyticsSessionRow> rows,
        List<AnalyticsRatingRow> ratings,
        DateTime nowUtc)
    {
        var topStudents = AnalyticsAggregator.Partners(rows, ratings, nowUtc)
            .Select(p => new TopStudentDto(
                p.PartnerId, p.PartnerName, p.SessionsCount, p.CompletedCount, p.TotalHours, p.LastSessionAt))
            .ToList();

        return new TutorAnalyticsResponse(
            period.Code,
            period.Granularity.ToString(),
            BuildKpis(rows, ratings, nowUtc),
            BuildSeries(period, rows, nowUtc),
            AnalyticsAggregator.ByStatus(rows),
            AnalyticsAggregator.BySessionType(rows),
            AnalyticsAggregator.RatingDistribution(ratings),
            topStudents);
    }

    private static TutorKpisDto BuildKpis(
        List<AnalyticsSessionRow> rows,
        List<AnalyticsRatingRow> ratings,
        DateTime nowUtc) =>
        new(
            rows.Count,
            AnalyticsAggregator.Count(rows, SessionStatus.Completed),
            rows.Count(r => AnalyticsAggregator.IsUpcoming(r, nowUtc)),
            AnalyticsAggregator.Count(rows, SessionStatus.Cancelled),
            AnalyticsAggregator.Count(rows, SessionStatus.LateCancelled),
            AnalyticsAggregator.CompletionRatePercent(rows, nowUtc),
            AnalyticsAggregator.CompletedHours(rows),
            AnalyticsAggregator.CompletedValue(rows),
            DonationsNotTracked,
            rows.Select(r => r.PartnerId).Distinct().Count(),
            AnalyticsAggregator.AverageScore(ratings),
            ratings.Count);

    private static List<TutorSessionsAndEarningsDto> BuildSeries(
        AnalyticsPeriod period,
        List<AnalyticsSessionRow> rows,
        DateTime nowUtc) =>
        AnalyticsAggregator.BuildBuckets(period, rows, nowUtc)
            .Select(bucket =>
            {
                var inBucket = AnalyticsAggregator.InBucket(rows, bucket, nowUtc);
                return new TutorSessionsAndEarningsDto(
                    bucket.Start,
                    bucket.Label,
                    AnalyticsAggregator.Count(inBucket, SessionStatus.Completed),
                    AnalyticsAggregator.CompletedHours(inBucket),
                    AnalyticsAggregator.CompletedValue(inBucket));
            })
            .ToList();
}
