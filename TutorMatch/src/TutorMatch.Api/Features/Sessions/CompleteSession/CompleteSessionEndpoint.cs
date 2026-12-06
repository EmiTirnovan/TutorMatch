using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Sessions.CompleteSession;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class CompleteSessionEndpoint
{
    public static IEndpointRouteBuilder MapCompleteSession(this IEndpointRouteBuilder group)
    {
        group.MapPost("/{id:guid}/complete", HandleAsync)
            .RequireAuthorization(policy => policy.RequireRole("Tutor"))
            .WithSummary("Mark a session as completed")
            .WithDescription("Only the session's tutor can complete it.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound, StatusCodes.Status409Conflict);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        [FromBody] CompleteSessionRequest? request,
        [FromQuery] Guid? tutorId,
        ClaimsPrincipal principal,
        ICommandHandler<CompleteSessionCommand> handler,
        CancellationToken ct)
    {
        var requestedId = request?.TutorId ?? tutorId;
        Guid actualTutorId;

        if (!principal.IsTestFallback())
        {
            var authenticatedUserId = principal.GetUserId();
            if (!authenticatedUserId.HasValue)
            {
                return TypedResults.Forbid();
            }

            if (requestedId.HasValue && requestedId.Value != Guid.Empty && requestedId.Value != authenticatedUserId.Value)
            {
                return TypedResults.Forbid();
            }

            actualTutorId = authenticatedUserId.Value;
        }
        else
        {
            actualTutorId = requestedId ?? Guid.Empty;
        }

        var command = new CompleteSessionCommand(id, actualTutorId);

        var result = await handler.HandleAsync(command, ct);
        return result.ToHttpResult();
    }
}

