using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;

namespace TutorMatch.Api.Features.Admin.GetTutorReports;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class GetAdminTutorReportsEndpoint
{
    public static IEndpointRouteBuilder MapGetAdminTutorReports(this IEndpointRouteBuilder group)
    {
        group.MapGet("/tutor-reports", HandleAsync)
            .WithSummary("List tutor reports")
            .WithDescription("Moderation queue, oldest first, with reporter and tutor profile details. status = All | Open | UnderReview | Resolved | Dismissed; page starts at 1, pageSize max 100 (default 20).")
            .Produces<GetAdminTutorReportsResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status400BadRequest);

        return group;
    }

    private static async Task<IResult> HandleAsync(
        [FromQuery] string? status,
        IQueryHandler<GetAdminTutorReportsQuery, Result<GetAdminTutorReportsResponse>> handler,
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await handler.HandleAsync(new GetAdminTutorReportsQuery(status, page, pageSize), ct);
        return result.ToHttpResult();
    }
}
