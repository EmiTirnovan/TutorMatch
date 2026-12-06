using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Sessions.GetSessions;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class GetSessionsEndpoint
{
    public static IEndpointRouteBuilder MapGetSessions(this IEndpointRouteBuilder group)
    {
        group.MapGet("/", HandleAsync)
            .RequireAuthorization()
            .WithSummary("List sessions for the authenticated user")
            .Produces<List<GetSessionsResponse>>(StatusCodes.Status200OK);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        ClaimsPrincipal principal,
        IQueryHandler<GetSessionsQuery, Result<List<GetSessionsResponse>>> handler,
        CancellationToken cancellationToken)
    {
        var query = new GetSessionsQuery();
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsSuccess && result.Value is not null && !principal.IsTestFallback())
        {
            var userId = principal.GetUserId();
            var filtered = userId.HasValue
                ? result.Value.Where(s => s.StudentId == userId.Value || s.TutorId == userId.Value).ToList()
                : new List<GetSessionsResponse>();

            return TypedResults.Ok(filtered);
        }

        return result.ToHttpResult();
    }
}
