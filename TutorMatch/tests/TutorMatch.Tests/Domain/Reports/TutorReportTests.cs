using FluentAssertions;
using TutorMatch.Api.Domain.Reports;
using Xunit;

namespace TutorMatch.Tests.Domain.Reports;

public class TutorReportTests
{
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
    private const string ValidDescription = "The tutor did not show up to the session.";

    private static TutorReport CreateReport(Guid? sessionId = null) =>
        new(Guid.NewGuid(), Guid.NewGuid(), TutorReportReason.NoShow, ValidDescription, Now, sessionId);

    [Fact]
    public void Given_ValidData_When_CreatingReport_Then_StartsOpenAndActive()
    {
        var tutorId = Guid.NewGuid();
        var reporterId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();

        var report = new TutorReport(
            tutorId, reporterId, TutorReportReason.Spam, "  Sends spam messages to students.  ", Now, sessionId);

        report.Id.Should().NotBeEmpty();
        report.TutorId.Should().Be(tutorId);
        report.ReporterUserId.Should().Be(reporterId);
        report.SessionId.Should().Be(sessionId);
        report.Reason.Should().Be(TutorReportReason.Spam);
        report.Description.Should().Be("Sends spam messages to students.");
        report.Status.Should().Be(TutorReportStatus.Open);
        report.IsActive.Should().BeTrue();
        report.CreatedAt.Should().Be(Now);
        report.AdminNotes.Should().BeNull();
        report.ReviewedAt.Should().BeNull();
        report.ReviewedByAdminId.Should().BeNull();
    }

    [Fact]
    public void Given_NoSession_When_CreatingReport_Then_SessionIdIsNull()
    {
        CreateReport().SessionId.Should().BeNull();
    }

    [Fact]
    public void Given_SameTutorAndReporter_When_CreatingReport_Then_ThrowsArgumentException()
    {
        var id = Guid.NewGuid();

        var act = () => new TutorReport(id, id, TutorReportReason.Other, ValidDescription, Now);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Given_EmptyIds_When_CreatingReport_Then_ThrowsArgumentException()
    {
        var emptyTutor = () => new TutorReport(Guid.Empty, Guid.NewGuid(), TutorReportReason.Other, ValidDescription, Now);
        var emptyReporter = () => new TutorReport(Guid.NewGuid(), Guid.Empty, TutorReportReason.Other, ValidDescription, Now);

        emptyTutor.Should().Throw<ArgumentException>();
        emptyReporter.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Given_EmptySessionId_When_CreatingReport_Then_ThrowsArgumentException()
    {
        var act = () => CreateReport(Guid.Empty);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Given_UndefinedReason_When_CreatingReport_Then_ThrowsArgumentException()
    {
        var act = () => new TutorReport(
            Guid.NewGuid(), Guid.NewGuid(), (TutorReportReason)999, ValidDescription, Now);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("too short")]
    public void Given_InvalidShortDescription_When_CreatingReport_Then_ThrowsArgumentException(string description)
    {
        var act = () => new TutorReport(
            Guid.NewGuid(), Guid.NewGuid(), TutorReportReason.Other, description, Now);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Given_DescriptionOfExactlyMinLength_When_CreatingReport_Then_Succeeds()
    {
        var report = new TutorReport(
            Guid.NewGuid(), Guid.NewGuid(), TutorReportReason.Other, new string('a', 10), Now);

        report.Description.Should().HaveLength(10);
    }

    [Fact]
    public void Given_DescriptionOfExactlyMaxLength_When_CreatingReport_Then_SucceedsAndOneMoreFails()
    {
        var ok = new TutorReport(
            Guid.NewGuid(), Guid.NewGuid(), TutorReportReason.Other, new string('a', 1000), Now);
        var tooLong = () => new TutorReport(
            Guid.NewGuid(), Guid.NewGuid(), TutorReportReason.Other, new string('a', 1001), Now);

        ok.Description.Should().HaveLength(1000);
        tooLong.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Given_MarkupInDescription_When_CreatingReport_Then_ThrowsArgumentException()
    {
        var act = () => new TutorReport(
            Guid.NewGuid(), Guid.NewGuid(), TutorReportReason.Other, "<script>alert('x')</script> bad tutor", Now);

        act.Should().Throw<ArgumentException>();
    }

    [Theory]
    [InlineData(TutorReportStatus.UnderReview, true)]
    [InlineData(TutorReportStatus.Resolved, false)]
    [InlineData(TutorReportStatus.Dismissed, false)]
    public void Given_OpenReport_When_Reviewing_Then_UpdatesStatusNotesAndAudit(TutorReportStatus status, bool stillActive)
    {
        var report = CreateReport();
        var adminId = Guid.NewGuid();
        var reviewedAt = Now.AddHours(2);

        report.Review(status, "  Checked with both parties.  ", adminId, reviewedAt);

        report.Status.Should().Be(status);
        report.IsActive.Should().Be(stillActive);
        report.AdminNotes.Should().Be("Checked with both parties.");
        report.ReviewedAt.Should().Be(reviewedAt);
        report.ReviewedByAdminId.Should().Be(adminId);
    }

    [Fact]
    public void Given_BlankNotes_When_Reviewing_Then_NotesAreNull()
    {
        var report = CreateReport();

        report.Review(TutorReportStatus.Dismissed, "   ", Guid.NewGuid(), Now);

        report.AdminNotes.Should().BeNull();
    }

    [Fact]
    public void Given_ReviewedReport_When_MovingBackToOpen_Then_ThrowsInvalidOperationException()
    {
        var report = CreateReport();
        report.Review(TutorReportStatus.Resolved, null, Guid.NewGuid(), Now);

        var act = () => report.Review(TutorReportStatus.Open, null, Guid.NewGuid(), Now);

        act.Should().Throw<InvalidOperationException>();
        report.Status.Should().Be(TutorReportStatus.Resolved);
    }

    [Fact]
    public void Given_EmptyAdminId_When_Reviewing_Then_ThrowsArgumentException()
    {
        var report = CreateReport();

        var act = () => report.Review(TutorReportStatus.Resolved, null, Guid.Empty, Now);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Given_UndefinedStatus_When_Reviewing_Then_ThrowsArgumentException()
    {
        var report = CreateReport();

        var act = () => report.Review((TutorReportStatus)999, null, Guid.NewGuid(), Now);

        act.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void Given_TooLongNotes_When_Reviewing_Then_ThrowsArgumentException()
    {
        var report = CreateReport();

        var act = () => report.Review(TutorReportStatus.Resolved, new string('n', 1001), Guid.NewGuid(), Now);

        act.Should().Throw<ArgumentException>();
    }
}
