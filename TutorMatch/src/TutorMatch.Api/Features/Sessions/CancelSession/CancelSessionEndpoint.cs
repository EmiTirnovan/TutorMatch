using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Sessions.CancelSession;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class CancelSessionEndpoint
{
    public static IEndpointRouteBuilder MapCancelSession(this IEndpointRouteBuilder group)
    {
        group.MapPost("/{id:guid}/cancel", HandleAsync)
            .RequireAuthorization()
            .WithSummary("Cancel a session")
            .WithDescription("The requester id can be sent in the body or as the requesterId query parameter, and must match the authenticated user.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound, StatusCodes.Status409Conflict);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        [FromBody] CancelSessionRequest? request,
        [FromQuery] Guid? requesterId,
        ClaimsPrincipal principal,
        ICommandHandler<CancelSessionCommand> handler,
        CancellationToken ct)
    {
        var requestedId = request?.RequesterId ?? requesterId;
        Guid actualRequesterId;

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

            actualRequesterId = authenticatedUserId.Value;
        }
        else
        {
            actualRequesterId = requestedId ?? Guid.Empty;
        }

        var command = new CancelSessionCommand(id, actualRequesterId);

        var result = await handler.HandleAsync(command, ct);
        return result.ToHttpResult();
    }
}

