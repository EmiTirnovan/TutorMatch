using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;

namespace TutorMatch.Api.Features.Admin.GetOverview;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class GetAdminOverviewEndpoint
{
    public static IEndpointRouteBuilder MapGetAdminOverview(this IEndpointRouteBuilder group)
    {
        group.MapGet("/overview", HandleAsync)
            .WithSummary("Platform KPIs")
            .WithDescription("Aggregated counts: users (total, active, suspended, by role), sessions (total, completed), open tutor reports and open platform issues.")
            .Produces<AdminOverviewResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden);

        return group;
    }

    private static async Task<IResult> HandleAsync(
        IQueryHandler<GetAdminOverviewQuery, Result<AdminOverviewResponse>> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new GetAdminOverviewQuery(), ct);
        return result.ToHttpResult();
    }
}
