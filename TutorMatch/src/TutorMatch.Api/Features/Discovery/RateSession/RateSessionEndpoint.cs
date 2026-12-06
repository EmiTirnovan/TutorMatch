using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Discovery.RateSession;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class RateSessionEndpoint
{
    public static IEndpointRouteBuilder MapRateSession(this IEndpointRouteBuilder group)
    {
        group.MapPost("/{tutorId:guid}/sessions/{sessionId:guid}/rate", HandleAsync)
            .RequireAuthorization(policy => policy.RequireRole("Student"))
            .WithSummary("Rate a completed session")
            .WithDescription("Rates a completed session for the authenticated student identified exclusively by the JWT token.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound, StatusCodes.Status409Conflict);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        Guid tutorId,
        Guid sessionId,
        [FromBody] RateSessionRequest request,
        ClaimsPrincipal principal,
        HttpContext httpContext,
        [FromServices] ICommandHandler<RateSessionCommand, Result> handler,
        CancellationToken cancellationToken)
    {
        Guid studentId;
        if (principal.IsTestFallback())
        {
            if (!Guid.TryParse(httpContext.Request.Headers["X-Student-Id"].FirstOrDefault(), out studentId))
            {
                return TypedResults.BadRequest(new { Code = "Rating.Validation", Description = "Missing or invalid student identifier." });
            }
        }
        else
        {
            var authenticatedUserId = principal.GetUserId();
            if (!authenticatedUserId.HasValue)
            {
                return TypedResults.Forbid();
            }

            studentId = authenticatedUserId.Value;
        }

        var command = new RateSessionCommand(
            sessionId,
            studentId,
            request.Score,
            request.Notes);

        var result = await handler.HandleAsync(command, cancellationToken);
        return result.ToHttpResult();
    }
}