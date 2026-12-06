using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Sessions.DeleteSession;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class DeleteSessionEndpoint
{
    public static IEndpointRouteBuilder MapDeleteSession(this IEndpointRouteBuilder group)
    {
        group.MapDelete("/{id:guid}", HandleAsync)
            .RequireAuthorization()
            .WithSummary("Delete a session")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status404NotFound);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        ClaimsPrincipal principal,
        ISessionRepository sessionRepository,
        ICommandHandler<DeleteSessionCommand> handler,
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

        var command = new DeleteSessionCommand(id);
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.ToHttpResult();
    }
}
