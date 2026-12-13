using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Features.SemanticSearch;

namespace TutorMatch.Api.Features.Auth.Logout;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class LogoutEndpoint
{
    public static IEndpointRouteBuilder MapLogout(this IEndpointRouteBuilder group)
    {
        group.MapPost("/logout", HandleAsync)
            .AllowAnonymous()
            .RequireRateLimiting(SemanticSearchRateLimiting.AuthPolicyName)
            .WithSummary("Revoke a refresh token to end the session")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesErrors(StatusCodes.Status400BadRequest);

        return group;
    }

    private static async Task<IResult> HandleAsync(
        LogoutRequest request,
        ICommandHandler<LogoutCommand, Result> handler,
        CancellationToken cancellationToken)
    {
        var command = new LogoutCommand(request.RefreshToken);
        var result = await handler.HandleAsync(command, cancellationToken);

        return result.ToHttpResult();
    }
}
