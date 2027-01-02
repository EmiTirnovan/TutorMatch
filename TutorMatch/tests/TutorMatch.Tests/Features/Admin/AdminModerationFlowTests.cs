using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Reports;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Admin.GetOverview;
using TutorMatch.Api.Features.Admin.GetTutorReports;
using TutorMatch.Api.Features.Admin.GetUsers;
using TutorMatch.Api.Features.Admin.SuspendUser;
using TutorMatch.Api.Features.Admin.UpdateTutorReport;
using TutorMatch.Api.Features.Auth;
using TutorMatch.Api.Features.Auth.Login;
using TutorMatch.Api.Features.Auth.Refresh;
using TutorMatch.Api.Features.Auth.Register;
using TutorMatch.Api.Features.Discovery.SearchTutors;
using Xunit;

namespace TutorMatch.Tests.Features.Admin;

public class AdminModerationFlowTests : AdminIntegrationTestBase
{
    private async Task<HttpResponseMessage> SuspendAsync(Guid userId, string? reason = "Violated community rules") =>
        await Client.PatchAsJsonAsync($"/api/admin/users/{userId}/suspend", new SuspendUserRequest(reason));

    private async Task<HttpResponseMessage> TryLoginAsync(string email) =>
        await Client.PostAsJsonAsync("/api/auth/login", new LoginRequest(email, UserPassword));

    private async Task<List<Guid>> SearchTutorIdsAsync()
    {
        var response = await Client.GetAsync("/api/tutors/search");
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<SearchTutorsResponse>();
        return body!.Tutors.Select(t => t.Id).ToList();
    }

    // ---- Authentication and seeding ----

    [Fact]
    public async Task Given_ConfiguredAdminSeed_When_LoggingInThroughTheApi_Then_ReturnsAdminRole()
    {
        var admin = await LoginAsync(AdminEmail, AdminPassword);

        admin.Role.Should().Be("Admin");
        admin.FullName.Should().Be("Seeded Admin");
    }

    [Fact]
    public async Task Given_AdminRoleInRegistration_When_Registering_Then_Returns400AndCreatesNoAccount()
    {
        var response = await Client.PostAsJsonAsync(
            "/api/auth/register",
            new RegisterRequest("wannabe@tutormatch.ro", UserPassword, "Wannabe Admin", "Admin"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        error!.Code.Should().Be("Auth.InvalidRole");
        WithDb(db => db.Users.Any(u => u.Email == "wannabe@tutormatch.ro")).Should().BeFalse();
    }

    // ---- Suspension ----

    [Fact]
    public async Task Given_SuspendedStudent_When_LoggingIn_Then_Returns403WithClearMessage()
    {
        var student = await RegisterAsync("student@tutormatch.ro", "Student");
        await LoginAsAdminAsync();
        (await SuspendAsync(student.UserId)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        ClearAuth();

        var response = await TryLoginAsync("student@tutormatch.ro");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        error!.Code.Should().Be("Auth.AccountSuspended");
        error.Description.Should().Contain("suspended");
    }

    [Fact]
    public async Task Given_SuspendedStudentWithRefreshToken_When_Refreshing_Then_Returns403()
    {
        var student = await RegisterAsync("student@tutormatch.ro", "Student");
        await LoginAsAdminAsync();
        await SuspendAsync(student.UserId);
        ClearAuth();

        var response = await Client.PostAsJsonAsync("/api/auth/refresh", new RefreshTokenRequest(student.RefreshToken));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        WithDb(db => db.RefreshTokens.Where(t => t.UserId == student.UserId).ToList().All(t => t.IsRevoked)).Should().BeTrue();
    }

    [Fact]
    public async Task Given_SuspendedThenUnsuspendedStudent_When_LoggingIn_Then_Succeeds()
    {
        var student = await RegisterAsync("student@tutormatch.ro", "Student");
        await LoginAsAdminAsync();
        await SuspendAsync(student.UserId);

        var unsuspend = await Client.PatchAsync($"/api/admin/users/{student.UserId}/unsuspend", null);
        ClearAuth();
        var login = await TryLoginAsync("student@tutormatch.ro");

        unsuspend.StatusCode.Should().Be(HttpStatusCode.NoContent);
        login.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Given_SuspendedTutor_When_SearchingTutors_Then_TutorDisappearsAndReturnsAfterUnsuspend()
    {
        var tutor = await RegisterAsync("tutor@tutormatch.ro", "Tutor", "Visible Tutor");
        (await SearchTutorIdsAsync()).Should().Contain(tutor.UserId);

        await LoginAsAdminAsync();
        await SuspendAsync(tutor.UserId);
        ClearAuth();
        (await SearchTutorIdsAsync()).Should().NotContain(tutor.UserId);

        await LoginAsAdminAsync();
        await Client.PatchAsync($"/api/admin/users/{tutor.UserId}/unsuspend", null);
        ClearAuth();
        (await SearchTutorIdsAsync()).Should().Contain(tutor.UserId);
    }

    [Fact]
    public async Task Given_AdminSuspendsSelf_When_Suspending_Then_Returns400AndAdminStaysActive()
    {
        var admin = await LoginAsAdminAsync();

        var response = await SuspendAsync(admin.UserId);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<ErrorResponse>())!.Code.Should().Be("Admin.CannotSuspendSelf");
        WithDb(db => db.Users.Single(u => u.Id == admin.UserId).IsSuspended).Should().BeFalse();
    }

    [Fact]
    public async Task Given_InvalidSuspendRequests_When_Suspending_Then_ReturnExpectedStatusCodes()
    {
        var student = await RegisterAsync("student@tutormatch.ro", "Student");
        await LoginAsAdminAsync();

        (await SuspendAsync(Guid.NewGuid())).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await SuspendAsync(student.UserId, reason: "  ")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await SuspendAsync(student.UserId)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await SuspendAsync(student.UserId)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Client.PatchAsync($"/api/admin/users/{Guid.NewGuid()}/unsuspend", null))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ---- Users and overview ----

    [Fact]
    public async Task Given_RegisteredUsers_When_ListingWithFilters_Then_ReturnsMatchingPage()
    {
        var student = await RegisterAsync("anna.student@tutormatch.ro", "Student", "Anna Student");
        await RegisterAsync("tom.tutor@tutormatch.ro", "Tutor", "Tom Tutor");
        await LoginAsAdminAsync();
        await SuspendAsync(student.UserId);

        var all = await Client.GetFromJsonAsync<GetAdminUsersResponse>("/api/admin/users");
        var suspended = await Client.GetFromJsonAsync<GetAdminUsersResponse>("/api/admin/users?status=Suspended");
        var tutors = await Client.GetFromJsonAsync<GetAdminUsersResponse>("/api/admin/users?role=Tutor&search=TOM");
        var paged = await Client.GetFromJsonAsync<GetAdminUsersResponse>("/api/admin/users?page=2&pageSize=2");

        all!.TotalCount.Should().Be(3);
        suspended!.Users.Should().ContainSingle().Which.Id.Should().Be(student.UserId);
        tutors!.Users.Should().ContainSingle().Which.FullName.Should().Be("Tom Tutor");
        paged!.Users.Should().HaveCount(1);
        paged.TotalCount.Should().Be(3);
    }

    [Fact]
    public async Task Given_InvalidUserFilters_When_Listing_Then_Returns400()
    {
        await LoginAsAdminAsync();

        (await Client.GetAsync("/api/admin/users?role=Hacker")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.GetAsync("/api/admin/users?pageSize=1000")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.GetAsync("/api/admin/users?page=0")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Given_PlatformActivity_When_GettingOverview_Then_ReflectsCurrentCounts()
    {
        var student = await RegisterAsync("student@tutormatch.ro", "Student");
        await RegisterAsync("tutor@tutormatch.ro", "Tutor");
        await LoginAsAdminAsync();
        await SuspendAsync(student.UserId);

        var overview = await Client.GetFromJsonAsync<AdminOverviewResponse>("/api/admin/overview");

        overview!.TotalUsers.Should().Be(3);
        overview.Students.Should().Be(1);
        overview.Tutors.Should().Be(1);
        overview.Admins.Should().Be(1);
        overview.SuspendedAccounts.Should().Be(1);
        overview.ActiveUsers.Should().Be(2);
    }

    // ---- Tutor report moderation ----

    private Guid SeedOpenReport(Guid tutorId, Guid reporterId)
    {
        return WithDb(db =>
        {
            var report = new TutorReport(
                tutorId, reporterId, TutorReportReason.NoShow, "The tutor did not attend the session.", DateTime.UtcNow);
            db.TutorReports.Add(report);
            db.SaveChanges();
            return report.Id;
        });
    }

    [Fact]
    public async Task Given_OpenReport_When_AdminResolvesAndSuspendsTutor_Then_TutorCannotLoginOrBeFound()
    {
        var tutor = await RegisterAsync("tutor@tutormatch.ro", "Tutor");
        var student = await RegisterAsync("student@tutormatch.ro", "Student");
        var reportId = SeedOpenReport(tutor.UserId, student.UserId);
        var admin = await LoginAsAdminAsync();

        var queue = await Client.GetFromJsonAsync<GetAdminTutorReportsResponse>("/api/admin/tutor-reports?status=Open");
        var overviewBefore = await Client.GetFromJsonAsync<AdminOverviewResponse>("/api/admin/overview");
        var moderate = await Client.PatchAsJsonAsync(
            $"/api/admin/tutor-reports/{reportId}",
            new UpdateTutorReportRequest("Resolved", "Confirmed no-show.", SuspendTutor: true));

        queue!.Reports.Should().ContainSingle().Which.Id.Should().Be(reportId);
        queue.Reports[0].TutorName.Should().NotBeNullOrEmpty();
        overviewBefore!.OpenTutorReports.Should().Be(1);

        moderate.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await moderate.Content.ReadFromJsonAsync<UpdateTutorReportResponse>();
        body!.Status.Should().Be("Resolved");
        body.TutorSuspended.Should().BeTrue();
        body.ReviewedByAdminId.Should().Be(admin.UserId);

        (await Client.GetFromJsonAsync<GetAdminTutorReportsResponse>("/api/admin/tutor-reports?status=Open"))!
            .Reports.Should().BeEmpty();
        (await Client.GetFromJsonAsync<AdminOverviewResponse>("/api/admin/overview"))!.OpenTutorReports.Should().Be(0);

        ClearAuth();
        (await TryLoginAsync("tutor@tutormatch.ro")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await SearchTutorIdsAsync()).Should().NotContain(tutor.UserId);
    }

    [Fact]
    public async Task Given_OpenReport_When_AdminDismissesWithoutSuspension_Then_TutorRemainsActive()
    {
        var tutor = await RegisterAsync("tutor@tutormatch.ro", "Tutor");
        var student = await RegisterAsync("student@tutormatch.ro", "Student");
        var reportId = SeedOpenReport(tutor.UserId, student.UserId);
        await LoginAsAdminAsync();

        var response = await Client.PatchAsJsonAsync(
            $"/api/admin/tutor-reports/{reportId}",
            new UpdateTutorReportRequest("Dismissed", "No evidence of wrongdoing."));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        ClearAuth();
        (await TryLoginAsync("tutor@tutormatch.ro")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await SearchTutorIdsAsync()).Should().Contain(tutor.UserId);
    }

    [Fact]
    public async Task Given_SeveralReports_When_ListingWithPaging_Then_ReturnsPagesAndRejectsInvalidPaging()
    {
        var tutor = await RegisterAsync("tutor@tutormatch.ro", "Tutor");
        var student = await RegisterAsync("student@tutormatch.ro", "Student");
        for (var i = 0; i < 3; i++)
        {
            SeedOpenReport(tutor.UserId, student.UserId);
        }

        await LoginAsAdminAsync();

        var firstPage = await Client.GetFromJsonAsync<GetAdminTutorReportsResponse>("/api/admin/tutor-reports?page=1&pageSize=2");
        var secondPage = await Client.GetFromJsonAsync<GetAdminTutorReportsResponse>("/api/admin/tutor-reports?page=2&pageSize=2");

        firstPage!.Reports.Should().HaveCount(2);
        firstPage.TotalCount.Should().Be(3);
        secondPage!.Reports.Should().HaveCount(1);
        secondPage.Page.Should().Be(2);
        firstPage.Reports.Select(r => r.Id).Should().NotIntersectWith(secondPage.Reports.Select(r => r.Id));
        (await Client.GetAsync("/api/admin/tutor-reports?pageSize=101")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.GetAsync("/api/admin/tutor-reports?page=0")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
    [Fact]
    public async Task Given_ClosedReport_When_ModeratingAgain_Then_Returns409()
    {
        var tutor = await RegisterAsync("tutor@tutormatch.ro", "Tutor");
        var student = await RegisterAsync("student@tutormatch.ro", "Student");
        var reportId = SeedOpenReport(tutor.UserId, student.UserId);
        await LoginAsAdminAsync();
        await Client.PatchAsJsonAsync($"/api/admin/tutor-reports/{reportId}", new UpdateTutorReportRequest("Dismissed", null));

        var response = await Client.PatchAsJsonAsync(
            $"/api/admin/tutor-reports/{reportId}", new UpdateTutorReportRequest("Resolved", null));

        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Given_InvalidModerationRequests_When_Moderating_Then_ReturnExpectedStatusCodes()
    {
        var tutor = await RegisterAsync("tutor@tutormatch.ro", "Tutor");
        var student = await RegisterAsync("student@tutormatch.ro", "Student");
        var reportId = SeedOpenReport(tutor.UserId, student.UserId);
        await LoginAsAdminAsync();

        (await Client.PatchAsJsonAsync($"/api/admin/tutor-reports/{reportId}", new UpdateTutorReportRequest("Banana", null)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PatchAsJsonAsync($"/api/admin/tutor-reports/{reportId}", new UpdateTutorReportRequest("Dismissed", null, true)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Client.PatchAsJsonAsync($"/api/admin/tutor-reports/{Guid.NewGuid()}", new UpdateTutorReportRequest("Resolved", null)))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Client.GetAsync("/api/admin/tutor-reports?status=Nope")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        WithDb(db => db.TutorReports.Single(r => r.Id == reportId).Status).Should().Be(TutorReportStatus.Open);
    }

    [Fact]
    public async Task Given_StudentToken_When_SuspendingAnotherUser_Then_Returns403AndNothingChanges()
    {
        var victim = await RegisterAsync("victim@tutormatch.ro", "Student");
        var attacker = await RegisterAsync("attacker@tutormatch.ro", "Student");
        Client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", attacker.Token);

        var response = await SuspendAsync(victim.UserId);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        WithDb(db => db.Users.Single(u => u.Id == victim.UserId).IsSuspended).Should().BeFalse();
    }
}
