using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Reports;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Infrastructure.Persistence;

namespace TutorMatch.Api.Features.Admin.GetOverview;

/// <summary>
/// Aggregated platform KPIs. Every figure is computed with a SQL COUNT; no entity is materialized.
/// </summary>
public class GetAdminOverviewQueryHandler : IQueryHandler<GetAdminOverviewQuery, Result<AdminOverviewResponse>>
{
    private readonly TutorMatchDbContext _dbContext;

    public GetAdminOverviewQueryHandler(TutorMatchDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<Result<AdminOverviewResponse>> HandleAsync(
        GetAdminOverviewQuery query,
        CancellationToken cancellationToken = default)
    {
        var users = _dbContext.Users.AsNoTracking();

        var totalUsers = await users.CountAsync(cancellationToken);
        var suspended = await users.CountAsync(u => u.IsSuspended, cancellationToken);
        var students = await users.CountAsync(u => u.Role == UserRoles.Student, cancellationToken);
        var tutors = await users.CountAsync(u => u.Role == UserRoles.Tutor, cancellationToken);
        var admins = await users.CountAsync(u => u.Role == UserRoles.Admin, cancellationToken);

        var totalSessions = await _dbContext.Sessions.CountAsync(cancellationToken);
        var completedSessions = await _dbContext.Sessions
            .CountAsync(s => s.Status == SessionStatus.Completed, cancellationToken);

        var openReports = await _dbContext.TutorReports
            .CountAsync(r => r.Status == TutorReportStatus.Open, cancellationToken);

        // Platform issues (#12) are not part of this module yet; the field keeps the contract stable.
        const int openPlatformIssues = 0;

        return Result<AdminOverviewResponse>.Success(new AdminOverviewResponse(
            totalUsers,
            totalUsers - suspended,
            students,
            tutors,
            admins,
            suspended,
            totalSessions,
            completedSessions,
            openReports,
            openPlatformIssues));
    }
}
