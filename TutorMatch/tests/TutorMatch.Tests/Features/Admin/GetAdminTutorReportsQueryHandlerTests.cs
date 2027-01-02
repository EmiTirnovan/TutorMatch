using FluentAssertions;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Reports;
using TutorMatch.Api.Domain.Tutors;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Admin.GetTutorReports;
using Xunit;

namespace TutorMatch.Tests.Features.Admin;

public class GetAdminTutorReportsQueryHandlerTests : AdminQueryTestBase
{
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);

    private readonly GetAdminTutorReportsQueryHandler _handler;
    private readonly User _tutorUser;
    private readonly User _reporter;
    private readonly User _admin;
    private readonly Tutor _tutor;

    public GetAdminTutorReportsQueryHandlerTests()
    {
        _handler = new GetAdminTutorReportsQueryHandler(Context);

        _tutorUser = new User(Guid.NewGuid(), "tutor@t.ro", "h", "Tutor One", UserRoles.Tutor);
        _reporter = new User(Guid.NewGuid(), "student@t.ro", "h", "Student One", UserRoles.Student);
        _admin = new User(Guid.NewGuid(), "admin@t.ro", "h", "Admin", UserRoles.Admin);
        _tutor = new Tutor("Tutor One", "tutor@t.ro", "Teaches math.", 75m, _tutorUser.Id);
        Context.Users.AddRange(_tutorUser, _reporter, _admin);
        Context.Tutors.Add(_tutor);
        Context.SaveChanges();
    }

    private TutorReport AddReport(TutorReportReason reason, DateTime createdAt, TutorReportStatus? reviewedAs = null)
    {
        var report = new TutorReport(_tutor.Id, _reporter.Id, reason, "A sufficiently long description.", createdAt);
        if (reviewedAs.HasValue)
        {
            report.Review(reviewedAs.Value, "Notes", _admin.Id, createdAt.AddHours(1));
        }

        Context.TutorReports.Add(report);
        Context.SaveChanges();
        return report;
    }

    [Fact]
    public async Task Given_Reports_When_Listing_Then_ReturnsOldestFirstWithTutorAndReporterDetails()
    {
        var newer = AddReport(TutorReportReason.Spam, Now);
        var older = AddReport(TutorReportReason.NoShow, Now.AddDays(-2));

        var result = await _handler.HandleAsync(new GetAdminTutorReportsQuery());

        result.IsSuccess.Should().BeTrue();
        result.Value.Reports.Select(r => r.Id).Should().ContainInOrder(older.Id, newer.Id);
        var dto = result.Value.Reports[0];
        dto.TutorId.Should().Be(_tutor.Id);
        dto.TutorName.Should().Be("Tutor One");
        dto.TutorEmail.Should().Be("tutor@t.ro");
        dto.TutorBio.Should().Be("Teaches math.");
        dto.TutorHourlyRate.Should().Be(75m);
        dto.TutorIsSuspended.Should().BeFalse();
        dto.ReporterName.Should().Be("Student One");
        dto.ReporterEmail.Should().Be("student@t.ro");
        dto.Reason.Should().Be("NoShow");
        dto.Status.Should().Be("Open");
    }

    [Fact]
    public async Task Given_SuspendedTutor_When_Listing_Then_FlagsTutorAsSuspended()
    {
        AddReport(TutorReportReason.Spam, Now);
        _tutorUser.Suspend("Abuse", Now);
        Context.SaveChanges();

        var result = await _handler.HandleAsync(new GetAdminTutorReportsQuery());

        result.Value.Reports.Single().TutorIsSuspended.Should().BeTrue();
    }

    [Theory]
    [InlineData("Open", 1)]
    [InlineData("open", 1)]
    [InlineData("UnderReview", 1)]
    [InlineData("Resolved", 1)]
    [InlineData("Dismissed", 1)]
    [InlineData("All", 4)]
    [InlineData(null, 4)]
    [InlineData("", 4)]
    public async Task Given_StatusFilter_When_Listing_Then_ReturnsOnlyMatchingReports(string? status, int expected)
    {
        AddReport(TutorReportReason.Spam, Now);
        AddReport(TutorReportReason.Spam, Now, TutorReportStatus.UnderReview);
        AddReport(TutorReportReason.Spam, Now, TutorReportStatus.Resolved);
        AddReport(TutorReportReason.Spam, Now, TutorReportStatus.Dismissed);

        var result = await _handler.HandleAsync(new GetAdminTutorReportsQuery(status));

        result.Value.Reports.Should().HaveCount(expected);
    }

    [Theory]
    [InlineData("Banana")]
    [InlineData("99")]
    public async Task Given_InvalidStatus_When_Listing_Then_ReturnsValidationError(string status)
    {
        var result = await _handler.HandleAsync(new GetAdminTutorReportsQuery(status));

        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Admin.InvalidReportStatus");
    }

    [Fact]
    public async Task Given_ManyReports_When_Paging_Then_ReturnsRequestedSliceInArrivalOrderWithFullTotal()
    {
        var created = Enumerable.Range(0, 5)
            .Select(i => AddReport(TutorReportReason.Spam, Now.AddHours(i)))
            .ToList();

        var first = await _handler.HandleAsync(new GetAdminTutorReportsQuery(Page: 1, PageSize: 2));
        var second = await _handler.HandleAsync(new GetAdminTutorReportsQuery(Page: 2, PageSize: 2));
        var last = await _handler.HandleAsync(new GetAdminTutorReportsQuery(Page: 3, PageSize: 2));
        var beyond = await _handler.HandleAsync(new GetAdminTutorReportsQuery(Page: 4, PageSize: 2));

        first.Value.Reports.Select(r => r.Id).Should().Equal(created[0].Id, created[1].Id);
        second.Value.Reports.Select(r => r.Id).Should().Equal(created[2].Id, created[3].Id);
        last.Value.Reports.Select(r => r.Id).Should().Equal(created[4].Id);
        beyond.Value.Reports.Should().BeEmpty();
        foreach (var page in new[] { first, second, last, beyond })
        {
            page.Value.TotalCount.Should().Be(5);
            page.Value.PageSize.Should().Be(2);
        }

        first.Value.Page.Should().Be(1);
        last.Value.Page.Should().Be(3);
    }

    [Fact]
    public async Task Given_ReportsWithIdenticalTimestamps_When_PagingThroughAll_Then_NoReportIsDuplicatedOrSkipped()
    {
        var created = Enumerable.Range(0, 7).Select(_ => AddReport(TutorReportReason.Other, Now)).ToList();

        var seen = new List<Guid>();
        for (var page = 1; page <= 4; page++)
        {
            var result = await _handler.HandleAsync(new GetAdminTutorReportsQuery(Page: page, PageSize: 2));
            seen.AddRange(result.Value.Reports.Select(r => r.Id));
        }

        seen.Should().HaveCount(7).And.OnlyHaveUniqueItems();
        seen.Should().BeEquivalentTo(created.Select(r => r.Id));
    }

    [Fact]
    public async Task Given_StatusFilterAndPaging_When_Listing_Then_TotalCountReflectsFilterNotTheWholeTable()
    {
        AddReport(TutorReportReason.Spam, Now);
        AddReport(TutorReportReason.Spam, Now.AddHours(1));
        AddReport(TutorReportReason.Spam, Now.AddHours(2), TutorReportStatus.Resolved);

        var result = await _handler.HandleAsync(new GetAdminTutorReportsQuery("Open", Page: 1, PageSize: 1));

        result.Value.Reports.Should().ContainSingle();
        result.Value.TotalCount.Should().Be(2);
    }

    [Fact]
    public async Task Given_DefaultQuery_When_Listing_Then_UsesFirstPageOfTwenty()
    {
        var result = await _handler.HandleAsync(new GetAdminTutorReportsQuery());

        result.Value.Page.Should().Be(1);
        result.Value.PageSize.Should().Be(20);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(-1, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public async Task Given_InvalidPaging_When_Listing_Then_ReturnsValidationError(int page, int pageSize)
    {
        var result = await _handler.HandleAsync(new GetAdminTutorReportsQuery(Page: page, PageSize: pageSize));

        result.IsFailure.Should().BeTrue();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Admin.InvalidReportFilter");
    }

    [Fact]
    public async Task Given_MaxPageSize_When_Listing_Then_IsAccepted()
    {
        var result = await _handler.HandleAsync(
            new GetAdminTutorReportsQuery(PageSize: GetAdminTutorReportsQueryHandler.MaxPageSize));

        result.IsSuccess.Should().BeTrue();
    }
    [Fact]
    public async Task Given_NoReports_When_Listing_Then_ReturnsEmptyList()
    {
        var result = await _handler.HandleAsync(new GetAdminTutorReportsQuery());

        result.IsSuccess.Should().BeTrue();
        result.Value.Reports.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_NullQuery_When_Listing_Then_ThrowsArgumentNullException()
    {
        var act = () => _handler.HandleAsync(null!);

        await act.Should().ThrowAsync<ArgumentNullException>();
    }
}
