using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Features.SemanticSearch;

namespace TutorMatch.Api.Features.Auth.Refresh;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class RefreshTokenEndpoint
{
    public static IEndpointRouteBuilder MapRefreshToken(this IEndpointRouteBuilder group)
    {
        group.MapPost("/refresh", HandleAsync)
            .AllowAnonymous()
            .RequireRateLimiting(SemanticSearchRateLimiting.AuthPolicyName)
            .WithSummary("Rotate a refresh token and issue a new JWT access token")
            .Produces<AuthResponse>(StatusCodes.Status200OK)
            .ProducesErrors(StatusCodes.Status400BadRequest, StatusCodes.Status401Unauthorized);

        return group;
    }

    private static async Task<IResult> HandleAsync(
        RefreshTokenRequest request,
        ICommandHandler<RefreshTokenCommand, Result<AuthResponse>> handler,
        CancellationToken cancellationToken)
    {
        var command = new RefreshTokenCommand(request.RefreshToken);
        var result = await handler.HandleAsync(command, cancellationToken);

        return result.ToHttpResult();
    }
}
