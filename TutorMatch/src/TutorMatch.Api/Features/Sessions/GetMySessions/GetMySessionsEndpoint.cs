using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Sessions.GetMySessions;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class GetMySessionsEndpoint
{
    public static IEndpointRouteBuilder MapGetMySessions(this IEndpointRouteBuilder group)
    {
        group.MapGet("/my", HandleAsync)
            .RequireAuthorization()
            .WithSummary("List my sessions")
            .WithDescription("Lists the sessions of a student or tutor (role), optionally filtered by status: Upcoming, Booked, Cancelled, LateCancelled, Completed.")
            .Produces<GetMySessionsResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status400BadRequest);
        return group;
    }

    private static async Task<IResult> HandleAsync(
        [FromQuery] Guid userId,
        [FromQuery] string role,
        [FromQuery] string? status,
        ClaimsPrincipal principal,
        IQueryHandler<GetMySessionsQuery, Result<GetMySessionsResponse>> handler,
        CancellationToken ct)
    {
        SessionStatus? sessionStatus = null;
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (status.Equals("Upcoming", StringComparison.OrdinalIgnoreCase))
            {
                sessionStatus = SessionStatus.Booked;
            }
            else if (Enum.TryParse<SessionStatus>(status, true, out var parsedStatus))
            {
                sessionStatus = parsedStatus;
            }
            else
            {
                var error = Error.Validation(
                    "Session.Validation",
                    $"Invalid status '{status}'. Allowed values are Upcoming, Booked, Cancelled, LateCancelled, Completed.");
                return Result<GetMySessionsResponse>.Failure(error).ToHttpResult();
            }
        }

        var isOwnSessions = principal.CanAccessResource(userId);
        var isPublicTutorSlotLookup =
            role.Equals("Tutor", StringComparison.OrdinalIgnoreCase) &&
            sessionStatus == SessionStatus.Booked;

        if (!isOwnSessions && !isPublicTutorSlotLookup)
        {
            return TypedResults.Forbid();
        }

        var query = new GetMySessionsQuery(userId, role, sessionStatus);
        var result = await handler.HandleAsync(query, ct);

        // When another user queries a tutor's booked slots for availability checking,
        // redact private session details (meeting links, notes, student identity, location).
        if (!isOwnSessions && result.IsSuccess && result.Value is not null)
        {
            var redacted = result.Value.Sessions.Select(s => s with
            {
                StudentId = Guid.Empty,
                StudentName = null,
                Subject = null,
                Notes = null,
                MeetingLink = null,
                LocationName = null,
                Latitude = null,
                Longitude = null,
                RatingNotes = null
            }).ToList();

            return TypedResults.Ok(new GetMySessionsResponse(redacted));
        }

        return result.ToHttpResult();
    }
}

