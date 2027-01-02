using FluentAssertions;
using Microsoft.Extensions.Time.Testing;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Reports;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Admin.Common;
using TutorMatch.Api.Features.Admin.UpdateTutorReport;
using TutorMatch.Tests.Common.Fakes;
using Xunit;

namespace TutorMatch.Tests.Features.Admin;

public class UpdateTutorReportCommandHandlerTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 10, 0, 0, TimeSpan.Zero);

    private readonly FakeTutorReportRepository _reportRepository = new();
    private readonly FakeUserRepository _userRepository = new();
    private readonly FakeRefreshTokenRepository _refreshTokenRepository = new();
    private readonly UpdateTutorReportCommandHandler _handler;
    private readonly Guid _adminId = Guid.NewGuid();
    private readonly User _tutor;
    private readonly TutorReport _report;

    public UpdateTutorReportCommandHandlerTests()
    {
        var service = new AccountSuspensionService(_userRepository, _refreshTokenRepository);
        _handler = new UpdateTutorReportCommandHandler(
            _reportRepository, _userRepository, service, new FakeTimeProvider(Now));

        _tutor = new User(Guid.NewGuid(), "tutor@tutormatch.ro", "hash", "Tutor", UserRoles.Tutor);
        _userRepository.Add(_tutor);
        _report = new TutorReport(
            _tutor.Id, Guid.NewGuid(), TutorReportReason.NoShow, "The tutor never joined the call.", Now.UtcDateTime);
        _reportRepository.Add(_report);
    }

    private UpdateTutorReportCommand Command(string? status, string? notes = null, bool suspend = false, Guid? reportId = null) =>
        new(_adminId, reportId ?? _report.Id, status, notes, suspend);

    [Theory]
    [InlineData("Resolved", TutorReportStatus.Resolved)]
    [InlineData("dismissed", TutorReportStatus.Dismissed)]
    [InlineData("UnderReview", TutorReportStatus.UnderReview)]
    public async Task Given_OpenReport_When_Moderating_Then_UpdatesStatusNotesAndAudit(string status, TutorReportStatus expected)
    {
        var result = await _handler.HandleAsync(Command(status, "Reviewed the evidence."));

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be(expected.ToString());
        result.Value.AdminNotes.Should().Be("Reviewed the evidence.");
        result.Value.ReviewedByAdminId.Should().Be(_adminId);
        result.Value.ReviewedAt.Should().Be(Now.UtcDateTime);
        result.Value.TutorSuspended.Should().BeFalse();
        _reportRepository.GetById(_report.Id)!.Status.Should().Be(expected);
        _userRepository.GetById(_tutor.Id)!.IsSuspended.Should().BeFalse();
    }

    [Fact]
    public async Task Given_ResolvedWithSuspendTutor_When_Moderating_Then_SuspendsTutorAndRevokesTokens()
    {
        _refreshTokenRepository.Add(new RefreshToken(
            Guid.NewGuid(), _tutor.Id, "h", Now.UtcDateTime, Now.UtcDateTime.AddDays(7)));

        var result = await _handler.HandleAsync(Command("Resolved", "Confirmed no-show.", suspend: true));

        result.IsSuccess.Should().BeTrue();
        result.Value.TutorSuspended.Should().BeTrue();
        var stored = _userRepository.GetById(_tutor.Id)!;
        stored.IsSuspended.Should().BeTrue();
        stored.SuspendedReason.Should().Contain(_report.Id.ToString());
        _refreshTokenRepository.GetByUserId(_tutor.Id).Should().OnlyContain(t => t.IsRevoked);
    }

    [Fact]
    public async Task Given_TutorAlreadySuspended_When_ModeratingWithSuspend_Then_SucceedsWithoutChangingSuspension()
    {
        _tutor.Suspend("Earlier reason", Now.UtcDateTime.AddDays(-1));

        var result = await _handler.HandleAsync(Command("Resolved", suspend: true));

        result.IsSuccess.Should().BeTrue();
        result.Value.TutorSuspended.Should().BeTrue();
        _userRepository.GetById(_tutor.Id)!.SuspendedReason.Should().Be("Earlier reason");
    }

    [Fact]
    public async Task Given_DismissedWithSuspendTutor_When_Moderating_Then_ReturnsValidationAndChangesNothing()
    {
        var result = await _handler.HandleAsync(Command("Dismissed", suspend: true));

        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Admin.SuspendRequiresActionableStatus");
        _userRepository.GetById(_tutor.Id)!.IsSuspended.Should().BeFalse();
        _reportRepository.GetById(_report.Id)!.Status.Should().Be(TutorReportStatus.Open);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Open")]
    [InlineData("Banana")]
    [InlineData("999")]
    public async Task Given_InvalidStatus_When_Moderating_Then_ReturnsValidationError(string? status)
    {
        var result = await _handler.HandleAsync(Command(status));

        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Admin.InvalidReportStatus");
        _reportRepository.UpdateCalls.Should().Be(0);
    }

    [Fact]
    public async Task Given_UnknownReport_When_Moderating_Then_ReturnsNotFound()
    {
        var result = await _handler.HandleAsync(Command("Resolved", reportId: Guid.NewGuid()));

        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Admin.ReportNotFound");
    }

    [Theory]
    [InlineData("Resolved")]
    [InlineData("Dismissed")]
    public async Task Given_ClosedReport_When_ModeratingAgain_Then_ReturnsConflictAndKeepsDecision(string firstStatus)
    {
        await _handler.HandleAsync(Command(firstStatus, "Final decision."));

        var result = await _handler.HandleAsync(Command("UnderReview", "Changed my mind."));

        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("Admin.ReportAlreadyClosed");
        _reportRepository.GetById(_report.Id)!.AdminNotes.Should().Be("Final decision.");
    }

    [Fact]
    public async Task Given_UnderReviewReport_When_LaterResolved_Then_Succeeds()
    {
        await _handler.HandleAsync(Command("UnderReview"));

        var result = await _handler.HandleAsync(Command("Resolved", "Done."));

        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be("Resolved");
    }

    [Fact]
    public async Task Given_TutorWithoutUserAccount_When_ModeratingWithSuspend_Then_ReturnsNotFoundAndDoesNotCloseReport()
    {
        var orphanReport = new TutorReport(
            Guid.NewGuid(), Guid.NewGuid(), TutorReportReason.Spam, "Sends unsolicited messages.", Now.UtcDateTime);
        _reportRepository.Add(orphanReport);

        var result = await _handler.HandleAsync(Command("Resolved", suspend: true, reportId: orphanReport.Id));

        result.Error.Type.Should().Be(ErrorType.NotFound);
        _reportRepository.GetById(orphanReport.Id)!.Status.Should().Be(TutorReportStatus.Open);
    }

    [Fact]
    public async Task Given_ReportedUserIsAdmin_When_ModeratingWithSuspend_Then_ReturnsValidation()
    {
        var adminTutor = new User(Guid.NewGuid(), "a2@tutormatch.ro", "hash", "Admin Tutor", UserRoles.Admin);
        _userRepository.Add(adminTutor);
        var report = new TutorReport(
            adminTutor.Id, Guid.NewGuid(), TutorReportReason.Other, "Something is wrong here.", Now.UtcDateTime);
        _reportRepository.Add(report);

        var result = await _handler.HandleAsync(Command("Resolved", suspend: true, reportId: report.Id));

        result.Error.Code.Should().Be("Admin.CannotSuspendAdmin");
        adminTutor.IsSuspended.Should().BeFalse();
    }

    [Fact]
    public async Task Given_TooLongNotes_When_Moderating_Then_ReturnsValidationAndDoesNotSuspend()
    {
        var result = await _handler.HandleAsync(Command("Resolved", new string('n', 1001), suspend: false));

        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Admin.InvalidReportReview");
        _reportRepository.GetById(_report.Id)!.Status.Should().Be(TutorReportStatus.Open);
    }

    [Fact]
    public async Task Given_NullCommand_When_Handling_Then_ThrowsArgumentNullException()
    {
        var act = () => _handler.HandleAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
