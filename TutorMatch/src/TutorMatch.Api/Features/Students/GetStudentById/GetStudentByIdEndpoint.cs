using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Features.Students.GetStudentById;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class GetStudentByIdEndpoint
{
    public static IEndpointRouteBuilder MapGetStudentById(this IEndpointRouteBuilder group)
    {
        group.MapGet("/{id:guid}", HandleAsync)
            .RequireAuthorization(policy => policy.RequireRole("Student"))
            .WithSummary("Get student profile by ID")
            .WithDescription("Retrieves the student's profile information.")
            .Produces<GetStudentByIdResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status404NotFound);

        return group;
    }

    private static async Task<IResult> HandleAsync(
        Guid id,
        ClaimsPrincipal principal,
        IQueryHandler<GetStudentByIdQuery, Result<GetStudentByIdResponse>> handler,
        CancellationToken cancellationToken)
    {
        if (!principal.CanAccessResource(id))
        {
            return TypedResults.Forbid();
        }

        var query = new GetStudentByIdQuery(id);
        var result = await handler.HandleAsync(query, cancellationToken);
        return result.ToHttpResult();
    }
}
