using FluentAssertions;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Reports;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Domain.Students;
using TutorMatch.Api.Domain.Tutors;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Admin.GetOverview;
using Xunit;

namespace TutorMatch.Tests.Features.Admin;

public class GetAdminOverviewQueryHandlerTests : AdminQueryTestBase
{
    private static readonly DateTime Now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task Given_EmptyDatabase_When_GettingOverview_Then_AllCountsAreZero()
    {
        var handler = new GetAdminOverviewQueryHandler(Context);

        var result = await handler.HandleAsync(new GetAdminOverviewQuery());

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().Be(new AdminOverviewResponse(0, 0, 0, 0, 0, 0, 0, 0, 0, 0));
    }

    [Fact]
    public async Task Given_MixedPlatformData_When_GettingOverview_Then_ReturnsAccurateKpis()
    {
        var admin = new User(Guid.NewGuid(), "admin@t.ro", "h", "Admin", UserRoles.Admin);
        var student1 = new User(Guid.NewGuid(), "s1@t.ro", "h", "S1", UserRoles.Student);
        var student2 = new User(Guid.NewGuid(), "s2@t.ro", "h", "S2", UserRoles.Student);
        var tutorUser = new User(Guid.NewGuid(), "t1@t.ro", "h", "T1", UserRoles.Tutor);
        var suspendedTutor = new User(Guid.NewGuid(), "t2@t.ro", "h", "T2", UserRoles.Tutor);
        suspendedTutor.Suspend("Abuse", Now);
        Context.Users.AddRange(admin, student1, student2, tutorUser, suspendedTutor);

        var tutor = new Tutor("T1", "t1@t.ro", "Bio", 50m, tutorUser.Id);
        var student = new Student(student1.Id, "S1", "s1@t.ro");
        Context.Tutors.Add(tutor);
        Context.Students.Add(student);

        Context.Sessions.Add(new Session(Guid.NewGuid(), tutor.Id, student.Id, Now.AddDays(-3), Now.AddDays(-3).AddHours(1), SessionStatus.Completed));
        Context.Sessions.Add(new Session(Guid.NewGuid(), tutor.Id, student.Id, Now.AddDays(-2), Now.AddDays(-2).AddHours(1), SessionStatus.Cancelled));
        Context.Sessions.Add(new Session(Guid.NewGuid(), tutor.Id, student.Id, Now.AddDays(2), Now.AddDays(2).AddHours(1), SessionStatus.Booked));

        Context.TutorReports.Add(new TutorReport(tutor.Id, student1.Id, TutorReportReason.Spam, "Sends spam messages.", Now));
        Context.TutorReports.Add(new TutorReport(tutor.Id, student2.Id, TutorReportReason.NoShow, "Did not show up at all.", Now));
        var reviewed = new TutorReport(tutor.Id, admin.Id, TutorReportReason.Other, "Reviewed already by staff.", Now);
        reviewed.Review(TutorReportStatus.Resolved, null, admin.Id, Now);
        Context.TutorReports.Add(reviewed);
        await Context.SaveChangesAsync();

        var result = await new GetAdminOverviewQueryHandler(Context).HandleAsync(new GetAdminOverviewQuery());

        result.IsSuccess.Should().BeTrue();
        var kpis = result.Value;
        kpis.TotalUsers.Should().Be(5);
        kpis.ActiveUsers.Should().Be(4);
        kpis.SuspendedAccounts.Should().Be(1);
        kpis.Students.Should().Be(2);
        kpis.Tutors.Should().Be(2);
        kpis.Admins.Should().Be(1);
        kpis.TotalSessions.Should().Be(3);
        kpis.CompletedSessions.Should().Be(1);
        kpis.OpenTutorReports.Should().Be(2);
        kpis.OpenPlatformIssues.Should().Be(0);
    }
}
