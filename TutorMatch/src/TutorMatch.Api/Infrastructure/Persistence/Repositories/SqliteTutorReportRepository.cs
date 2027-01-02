using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Domain.Reports;

namespace TutorMatch.Api.Infrastructure.Persistence.Repositories;

// SQLite persistence implementation is infrastructure glue and is excluded from unit-test coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class SqliteTutorReportRepository : ITutorReportRepository
{
    private readonly TutorMatchDbContext _context;

    public SqliteTutorReportRepository(TutorMatchDbContext context)
    {
        _context = context;
    }

    public void Add(TutorReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        _context.TutorReports.Add(report);
        _context.SaveChanges();
    }

    public TutorReport? GetById(Guid id)
    {
        return _context.TutorReports.Find(id);
    }

    public void Update(TutorReport report)
    {
        ArgumentNullException.ThrowIfNull(report);

        if (_context.Entry(report).State == EntityState.Detached)
        {
            _context.TutorReports.Update(report);
        }

        _context.SaveChanges();
    }
}
