using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Features.Analytics.Common;
using TutorMatch.Api.Infrastructure.Persistence;

namespace TutorMatch.Api.Features.Analytics.GetStudentAnalytics;

/// <summary>
/// Aggregates the analytics dashboard for the authenticated student. Only the student's own
/// sessions in the requested period are read (AsNoTracking, filtered in SQL), never the full table.
/// </summary>
public class GetStudentAnalyticsQueryHandler : IQueryHandler<GetStudentAnalyticsQuery, Result<StudentAnalyticsResponse>>
{
    private readonly TutorMatchDbContext _dbContext;
    private readonly TimeProvider _timeProvider;

    public GetStudentAnalyticsQueryHandler(TutorMatchDbContext dbContext, TimeProvider timeProvider)
    {
        _dbContext = dbContext;
        _timeProvider = timeProvider;
    }

    public async Task<Result<StudentAnalyticsResponse>> HandleAsync(
        GetStudentAnalyticsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.StudentId == Guid.Empty)
        {
            return Result<StudentAnalyticsResponse>.Failure(
                Error.Validation("Analytics.Validation", "StudentId cannot be empty."));
        }

        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;
        if (!AnalyticsPeriod.TryParse(query.Period, nowUtc, out var period))
        {
            return Result<StudentAnalyticsResponse>.Failure(Error.Validation(
                "Analytics.Validation",
                $"Invalid period '{query.Period}'. Allowed values are {AnalyticsPeriod.AllowedValues}."));
        }

        var sessions = FilteredSessions(query.StudentId, period);
        var rows = await LoadRowsAsync(sessions, cancellationToken);
        var ratings = await LoadRatingsAsync(query.StudentId, sessions, cancellationToken);

        return Result<StudentAnalyticsResponse>.Success(BuildResponse(period, rows, ratings, nowUtc));
    }

    private IQueryable<Session> FilteredSessions(Guid studentId, AnalyticsPeriod period)
    {
        var sessions = _dbContext.Sessions.AsNoTracking().Where(s => s.StudentId == studentId);
        if (period.FromUtc.HasValue)
        {
            var from = period.FromUtc.Value;
            sessions = sessions.Where(s => s.Interval.Start >= from);
        }

        return sessions;
    }

    private Task<List<AnalyticsSessionRow>> LoadRowsAsync(IQueryable<Session> sessions, CancellationToken ct) =>
        (from s in sessions
         join t in _dbContext.Tutors.AsNoTracking() on s.TutorId equals t.Id
         select new AnalyticsSessionRow(
             s.Id, t.Id, t.Name, t.HourlyRate, s.Status, s.Type, s.Interval.Start, s.Interval.End, s.Subject))
        .ToListAsync(ct);

    private Task<List<AnalyticsRatingRow>> LoadRatingsAsync(Guid studentId, IQueryable<Session> sessions, CancellationToken ct) =>
        (from r in _dbContext.Ratings.AsNoTracking()
         where r.StudentId == studentId
         join s in sessions on r.SessionId equals s.Id
         select new AnalyticsRatingRow(r.SessionId, r.Score))
        .ToListAsync(ct);

    private static StudentAnalyticsResponse BuildResponse(
        AnalyticsPeriod period,
        List<AnalyticsSessionRow> rows,
        List<AnalyticsRatingRow> ratings,
        DateTime nowUtc)
    {
        var topTutors = AnalyticsAggregator.Partners(rows, ratings, nowUtc)
            .Select(p => new TopTutorDto(
                p.PartnerId, p.PartnerName, p.SessionsCount, p.CompletedCount, p.TotalHours, p.LastSessionAt, p.AverageRating))
            .ToList();

        return new StudentAnalyticsResponse(
            period.Code,
            period.Granularity.ToString(),
            BuildKpis(rows, ratings, nowUtc),
            BuildSeries(period, rows, nowUtc),
            AnalyticsAggregator.ByStatus(rows),
            AnalyticsAggregator.BySessionType(rows),
            AnalyticsAggregator.TopSubjects(rows),
            topTutors);
    }

    private static StudentKpisDto BuildKpis(
        List<AnalyticsSessionRow> rows,
        List<AnalyticsRatingRow> ratings,
        DateTime nowUtc) =>
        new(
            rows.Count,
            AnalyticsAggregator.Count(rows, SessionStatus.Completed),
            rows.Count(r => AnalyticsAggregator.IsUpcoming(r, nowUtc)),
            AnalyticsAggregator.Count(rows, SessionStatus.Cancelled),
            AnalyticsAggregator.Count(rows, SessionStatus.LateCancelled),
            AnalyticsAggregator.CompletedHours(rows),
            AnalyticsAggregator.CompletedValue(rows),
            rows.Select(r => r.PartnerId).Distinct().Count(),
            AnalyticsAggregator.AverageScore(ratings));

    private static List<StudentSessionsOverTimeDto> BuildSeries(
        AnalyticsPeriod period,
        List<AnalyticsSessionRow> rows,
        DateTime nowUtc) =>
        AnalyticsAggregator.BuildBuckets(period, rows, nowUtc)
            .Select(bucket =>
            {
                var inBucket = AnalyticsAggregator.InBucket(rows, bucket, nowUtc);
                return new StudentSessionsOverTimeDto(
                    bucket.Start,
                    bucket.Label,
                    inBucket.Count,
                    AnalyticsAggregator.Count(inBucket, SessionStatus.Completed),
                    AnalyticsAggregator.CompletedHours(inBucket));
            })
            .ToList();
}
