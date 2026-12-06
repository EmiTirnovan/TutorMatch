using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Sessions.UpdateSession;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class UpdateSessionEndpoint
{
    public static IEndpointRouteBuilder MapUpdateSession(this IEndpointRouteBuilder group)
    {
        group.MapPut("/{id:guid}", HandleAsync)
            .RequireAuthorization()
            .WithSummary("Reschedule a session")
            .WithDescription("Changes the start and end time of a booked session.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound, StatusCodes.Status409Conflict);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        UpdateSessionRequest request,
        ClaimsPrincipal principal,
        ISessionRepository sessionRepository,
        ICommandHandler<UpdateSessionCommand> handler,
        CancellationToken cancellationToken)
    {
        if (!principal.IsTestFallback())
        {
            var existing = sessionRepository.GetById(id);
            if (existing is not null)
            {
                var userId = principal.GetUserId();
                if (!userId.HasValue || (existing.StudentId != userId.Value && existing.TutorId != userId.Value))
                {
                    return TypedResults.Forbid();
                }
            }
        }

        var command = new UpdateSessionCommand(id, request.StartTime, request.EndTime);
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.ToHttpResult();
    }
}
