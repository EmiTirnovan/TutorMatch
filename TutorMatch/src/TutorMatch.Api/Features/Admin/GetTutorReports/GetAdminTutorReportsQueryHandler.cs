using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Reports;
using TutorMatch.Api.Infrastructure.Persistence;

namespace TutorMatch.Api.Features.Admin.GetTutorReports;

public class GetAdminTutorReportsQueryHandler
    : IQueryHandler<GetAdminTutorReportsQuery, Result<GetAdminTutorReportsResponse>>
{
    public const int MaxPageSize = 100;

    private readonly TutorMatchDbContext _dbContext;

    public GetAdminTutorReportsQueryHandler(TutorMatchDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Result<GetAdminTutorReportsResponse>> HandleAsync(
        GetAdminTutorReportsQuery query,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(query);

        if (query.Page < 1)
        {
            return InvalidFilter("Admin.InvalidReportFilter", "Page must be at least 1.");
        }

        if (query.PageSize < 1 || query.PageSize > MaxPageSize)
        {
            return InvalidFilter("Admin.InvalidReportFilter", $"PageSize must be between 1 and {MaxPageSize}.");
        }

        TutorReportStatus? status = null;
        if (!string.IsNullOrWhiteSpace(query.Status) &&
            !query.Status.Trim().Equals("All", StringComparison.OrdinalIgnoreCase))
        {
            if (!Enum.TryParse<TutorReportStatus>(query.Status.Trim(), ignoreCase: true, out var parsed) ||
                !Enum.IsDefined(parsed))
            {
                return InvalidFilter(
                    "Admin.InvalidReportStatus",
                    "Status must be one of: All, Open, UnderReview, Resolved, Dismissed.");
            }

            status = parsed;
        }

        var reports = _dbContext.TutorReports.AsNoTracking();
        if (status.HasValue)
        {
            reports = reports.Where(r => r.Status == status.Value);
        }

        var totalCount = await reports.CountAsync(cancellationToken);

        // Oldest first so the moderation queue is worked in arrival order; Id keeps page boundaries stable.
        var rows = await reports
            .OrderBy(r => r.CreatedAt)
            .ThenBy(r => r.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(r => new AdminTutorReportDto(
                r.Id,
                r.TutorId,
                _dbContext.Tutors.Where(t => t.Id == r.TutorId).Select(t => t.Name).FirstOrDefault(),
                _dbContext.Tutors.Where(t => t.Id == r.TutorId).Select(t => t.Email).FirstOrDefault(),
                _dbContext.Tutors.Where(t => t.Id == r.TutorId).Select(t => t.Bio).FirstOrDefault(),
                _dbContext.Tutors.Where(t => t.Id == r.TutorId).Select(t => (decimal?)t.HourlyRate).FirstOrDefault(),
                _dbContext.Users.Any(u => u.Id == r.TutorId && u.IsSuspended),
                r.ReporterUserId,
                _dbContext.Users.Where(u => u.Id == r.ReporterUserId).Select(u => u.FullName).FirstOrDefault(),
                _dbContext.Users.Where(u => u.Id == r.ReporterUserId).Select(u => u.Email).FirstOrDefault(),
                r.SessionId,
                r.Reason.ToString(),
                r.Description,
                r.Status.ToString(),
                r.AdminNotes,
                r.CreatedAt,
                r.ReviewedAt,
                r.ReviewedByAdminId))
            .ToListAsync(cancellationToken);

        return Result<GetAdminTutorReportsResponse>.Success(new GetAdminTutorReportsResponse(
            rows,
            totalCount,
            query.Page,
            query.PageSize));
    }

    private static Result<GetAdminTutorReportsResponse> InvalidFilter(string code, string description) =>
        Result<GetAdminTutorReportsResponse>.Failure(Error.Validation(code, description));
}
