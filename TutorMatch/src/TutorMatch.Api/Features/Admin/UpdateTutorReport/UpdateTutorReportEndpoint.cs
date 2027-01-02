using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Admin.UpdateTutorReport;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class UpdateTutorReportEndpoint
{
    public static IEndpointRouteBuilder MapUpdateTutorReport(this IEndpointRouteBuilder group)
    {
        group.MapPatch("/tutor-reports/{id:guid}", HandleAsync)
            .WithSummary("Moderate a tutor report")
            .WithDescription("Sets status (UnderReview | Resolved | Dismissed) and admin notes, and can suspend the reported tutor (only with UnderReview or Resolved). Closed reports cannot be changed.")
            .Produces<UpdateTutorReportResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status400BadRequest, StatusCodes.Status404NotFound, StatusCodes.Status409Conflict);

        return group;
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        UpdateTutorReportRequest request,
        ClaimsPrincipal principal,
        ICommandHandler<UpdateTutorReportCommand, Result<UpdateTutorReportResponse>> handler,
        CancellationToken ct)
    {
        var adminId = principal.GetUserId();
        if (adminId is null)
        {
            return TypedResults.Unauthorized();
        }

        var command = new UpdateTutorReportCommand(
            adminId.Value, id, request.Status, request.AdminNotes, request.SuspendTutor);
        var result = await handler.HandleAsync(command, ct);
        return result.ToHttpResult();
    }
}
