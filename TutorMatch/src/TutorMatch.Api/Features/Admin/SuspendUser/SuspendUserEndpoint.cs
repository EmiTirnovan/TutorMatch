using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Admin.SuspendUser;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class SuspendUserEndpoint
{
    public static IEndpointRouteBuilder MapSuspendUser(this IEndpointRouteBuilder group)
    {
        group.MapPatch("/users/{id:guid}/suspend", HandleAsync)
            .WithSummary("Suspend a user")
            .WithDescription("Blocks login and token refresh and revokes the user's refresh tokens. Requires a reason. Admins cannot suspend themselves or other admins.")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound, StatusCodes.Status409Conflict);

        return group;
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        SuspendUserRequest request,
        ClaimsPrincipal principal,
        ICommandHandler<SuspendUserCommand> handler,
        CancellationToken ct)
    {
        var adminId = principal.GetUserId();
        if (adminId is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await handler.HandleAsync(new SuspendUserCommand(adminId.Value, id, request.Reason), ct);
        return result.ToHttpResult();
    }
}
