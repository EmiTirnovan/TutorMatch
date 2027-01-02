using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Admin.GetOverview;
using TutorMatch.Api.Features.Admin.GetTutorReports;
using TutorMatch.Api.Features.Admin.GetUsers;
using TutorMatch.Api.Features.Admin.SuspendUser;
using TutorMatch.Api.Features.Admin.UnsuspendUser;
using TutorMatch.Api.Features.Admin.UpdateTutorReport;

namespace TutorMatch.Api.Features.Admin;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class AdminEndpoints
{
    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        // Authorization is applied once on the group so every admin route, present or future, is protected.
        var group = app.MapGroup("/api/admin")
            .WithTags("Admin")
            .RequireAuthorization(policy => policy.RequireRole(UserRoles.Admin));

        group.MapGetAdminOverview();
        group.MapGetAdminUsers();
        group.MapSuspendUser();
        group.MapUnsuspendUser();
        group.MapGetAdminTutorReports();
        group.MapUpdateTutorReport();

        return app;
    }
}
