using TutorMatch.Api.Domain.Reports;

namespace TutorMatch.Tests.Common.Fakes;

public class FakeTutorReportRepository : ITutorReportRepository
{
    private readonly Dictionary<Guid, TutorReport> _reports = new();

    public int UpdateCalls { get; private set; }

    public void Add(TutorReport report)
    {
        _reports[report.Id] = report;
    }

    public TutorReport? GetById(Guid id)
    {
        return _reports.TryGetValue(id, out var report) ? report : null;
    }

    public void Update(TutorReport report)
    {
        UpdateCalls++;
        _reports[report.Id] = report;
    }
}
