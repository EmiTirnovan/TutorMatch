using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Features.Analytics.GetStudentAnalytics;
using TutorMatch.Api.Features.Analytics.GetTutorAnalytics;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Analytics;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class AnalyticsEndpoints
{
    public static IEndpointRouteBuilder MapAnalyticsEndpoints(this IEndpointRouteBuilder app)
    {
        MapRoutes(app.MapGroup("/api/v2/analytics").WithTags("Analytics").WithGroupName("v2"));
        MapRoutes(app.MapGroup("/api/v1/analytics").WithTags("Analytics").WithGroupName("v1"));
        MapRoutes(app.MapGroup("/api/analytics").WithTags("Analytics (unversioned)").WithGroupName("v1"));
        return app;
    }

    private static void MapRoutes(RouteGroupBuilder group)
    {
        group.MapGet("/student", HandleStudentAsync)
            .RequireAuthorization(policy => policy.RequireRole("Student"))
            .WithSummary("Student analytics dashboard")
            .WithDescription("KPIs, sessions over time, distributions and top tutors for the authenticated student. period = 30d | 90d | 12m | all (default 30d).")
            .Produces<StudentAnalyticsResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status400BadRequest);

        group.MapGet("/tutor", HandleTutorAsync)
            .RequireAuthorization(policy => policy.RequireRole("Tutor"))
            .WithSummary("Tutor analytics dashboard")
            .WithDescription("KPIs, sessions and estimated earnings over time, distributions and top students for the authenticated tutor. period = 30d | 90d | 12m | all (default 30d).")
            .Produces<TutorAnalyticsResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound);
    }

    private static async Task<IResult> HandleStudentAsync(
        [FromQuery] string? period,
        ClaimsPrincipal principal,
        IQueryHandler<GetStudentAnalyticsQuery, Result<StudentAnalyticsResponse>> handler,
        CancellationToken ct)
    {
        var userId = principal.GetUserId();
        if (userId is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await handler.HandleAsync(new GetStudentAnalyticsQuery(userId.Value, period), ct);
        return result.ToHttpResult();
    }

    private static async Task<IResult> HandleTutorAsync(
        [FromQuery] string? period,
        ClaimsPrincipal principal,
        IQueryHandler<GetTutorAnalyticsQuery, Result<TutorAnalyticsResponse>> handler,
        CancellationToken ct)
    {
        var userId = principal.GetUserId();
        if (userId is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await handler.HandleAsync(new GetTutorAnalyticsQuery(userId.Value, period), ct);
        return result.ToHttpResult();
    }
}
