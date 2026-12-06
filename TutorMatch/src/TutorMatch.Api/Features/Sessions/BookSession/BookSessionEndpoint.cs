using System.ComponentModel;
using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Sessions.BookSession;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class BookSessionEndpoint
{
    public static IEndpointRouteBuilder MapBookSession(this IEndpointRouteBuilder group)
    {
        group.MapPost("/", HandleAsync)
            .RequireAuthorization()
            .WithSummary("Book a tutoring session")
            .WithDescription("Books a session for the authenticated student. Online sessions get a generated Google Meet link; physical sessions require LocationName, Latitude and Longitude. Returns 500 (Session.MeetingLinkFailed) when the meeting link cannot be created.")
            .Produces<BookSessionResponse>(StatusCodes.Status201Created)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound, StatusCodes.Status409Conflict, StatusCodes.Status500InternalServerError);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        [FromHeader(Name = "X-Student-Id"), Description("Id of the student making the request.")] Guid studentId,
        BookSessionRequest request,
        ClaimsPrincipal principal,
        ICommandHandler<BookSessionCommand, Result<BookSessionResponse>> handler,
        CancellationToken cancellationToken)
    {
        if (!principal.CanAccessResource(studentId))
        {
            return TypedResults.Forbid();
        }

        var command = new BookSessionCommand(
            request.TutorId,
            studentId,
            request.StartTime,
            request.EndTime,
            request.Subject,
            request.Notes,
            request.Type,
            request.LocationName,
            request.Latitude,
            request.Longitude);

        var result = await handler.HandleAsync(command, cancellationToken);

        return result.ToHttpResult(response => TypedResults.Created($"/api/sessions/{response.Id}", response));
    }
}
