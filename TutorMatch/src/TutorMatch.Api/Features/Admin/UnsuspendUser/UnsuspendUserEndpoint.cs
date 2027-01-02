using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;

namespace TutorMatch.Api.Features.Admin.UnsuspendUser;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class UnsuspendUserEndpoint
{
    public static IEndpointRouteBuilder MapUnsuspendUser(this IEndpointRouteBuilder group)
    {
        group.MapPatch("/users/{id:guid}/unsuspend", HandleAsync)
            .WithSummary("Lift a user's suspension")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status404NotFound, StatusCodes.Status409Conflict);

        return group;
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        ICommandHandler<UnsuspendUserCommand> handler,
        CancellationToken ct)
    {
        var result = await handler.HandleAsync(new UnsuspendUserCommand(id), ct);
        return result.ToHttpResult();
    }
}
