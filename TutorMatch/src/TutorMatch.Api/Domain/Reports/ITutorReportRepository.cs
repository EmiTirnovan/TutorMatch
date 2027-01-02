namespace TutorMatch.Api.Domain.Reports;

public interface ITutorReportRepository
{
    void Add(TutorReport report);
    TutorReport? GetById(Guid id);
    void Update(TutorReport report);
}
