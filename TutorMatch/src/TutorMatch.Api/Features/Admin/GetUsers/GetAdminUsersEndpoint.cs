using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;

namespace TutorMatch.Api.Features.Admin.GetUsers;

// Minimal API endpoint wiring is not unit-testable and is excluded from coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class GetAdminUsersEndpoint
{
    public static IEndpointRouteBuilder MapGetAdminUsers(this IEndpointRouteBuilder group)
    {
        group.MapGet("/users", HandleAsync)
            .WithSummary("List users")
            .WithDescription("Paginated users. search matches name or email; role = All | Student | Tutor | Admin; status = All | Active | Suspended; pageSize max 100.")
            .Produces<GetAdminUsersResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status403Forbidden)
            .ProducesErrors(StatusCodes.Status400BadRequest);

        return group;
    }

    private static async Task<IResult> HandleAsync(
        [FromQuery] string? search,
        [FromQuery] string? role,
        [FromQuery] string? status,
        IQueryHandler<GetAdminUsersQuery, Result<GetAdminUsersResponse>> handler,
        CancellationToken ct,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20)
    {
        var result = await handler.HandleAsync(new GetAdminUsersQuery(search, role, status, page, pageSize), ct);
        return result.ToHttpResult();
    }
}
