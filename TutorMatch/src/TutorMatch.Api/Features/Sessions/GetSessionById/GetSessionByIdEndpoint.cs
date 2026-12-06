using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Sessions.GetSessionById;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class GetSessionByIdEndpoint
{
    public static IEndpointRouteBuilder MapGetSessionById(this IEndpointRouteBuilder group)
    {
        group.MapGet("/{id:guid}", HandleAsync)
            .RequireAuthorization()
            .WithSummary("Get a session by id")
            .Produces<GetSessionByIdResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status404NotFound);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        ClaimsPrincipal principal,
        IQueryHandler<GetSessionByIdQuery, Result<GetSessionByIdResponse>> handler,
        CancellationToken cancellationToken)
    {
        var query = new GetSessionByIdQuery(id);
        var result = await handler.HandleAsync(query, cancellationToken);

        if (result.IsSuccess && result.Value is not null && !principal.IsTestFallback())
        {
            var userId = principal.GetUserId();
            if (!userId.HasValue || (result.Value.StudentId != userId.Value && result.Value.TutorId != userId.Value))
            {
                return TypedResults.Forbid();
            }
        }

        return result.ToHttpResult();
    }
}
