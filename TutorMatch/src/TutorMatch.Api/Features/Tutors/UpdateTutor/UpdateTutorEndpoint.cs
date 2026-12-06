using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Tutors.UpdateTutor;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class UpdateTutorEndpoint
{
    public static IEndpointRouteBuilder MapUpdateTutor(this IEndpointRouteBuilder group)
    {
        group.MapPut("/{id:guid}", HandleAsync)
            .RequireAuthorization(policy => policy.RequireRole("Tutor"))
            .WithSummary("Update a tutor profile")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound, StatusCodes.Status409Conflict);

        group.MapPut("/{id:guid}/profile", HandleAsync)
            .RequireAuthorization(policy => policy.RequireRole("Tutor"))
            .WithSummary("Update a tutor profile (alias)")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound, StatusCodes.Status409Conflict);

        return group;
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        UpdateTutorRequest request,
        ClaimsPrincipal principal,
        ICommandHandler<UpdateTutorCommand> handler,
        CancellationToken cancellationToken)
    {
        if (!principal.CanAccessResource(id))
        {
            return TypedResults.Forbid();
        }

        var command = new UpdateTutorCommand(id, request.Name, request.Bio, request.HourlyRate, request.Subjects);
        var result = await handler.HandleAsync(command, cancellationToken);
        return result.ToHttpResult();
    }
}
