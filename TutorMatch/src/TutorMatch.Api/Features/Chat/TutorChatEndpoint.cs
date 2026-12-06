using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;

namespace TutorMatch.Api.Features.Chat;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class TutorChatEndpoint
{
    public static IEndpointRouteBuilder MapTutorChatEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v2/chat", HandleAsync)
           .WithTags("Chat")
           .WithGroupName("v2")
           .RequireAuthorization()
           .RequireRateLimiting(TutorChatRateLimiting.PolicyName)
           .WithSummary("Chat with the tutor-matching assistant")
           .WithDescription("Send the whole conversation (roles user/assistant, last one from the user). The assistant asks clarifying questions and, once it knows the need, searches tutors; suggestedTutors holds the tutors that search returned. 400 for an invalid conversation, 503 when the AI model is unreachable.")
           .Produces<TutorChatResponse>(StatusCodes.Status200OK)
           .ProducesErrors(StatusCodes.Status400BadRequest, StatusCodes.Status503ServiceUnavailable);

        return app;
    }

    private static async Task<IResult> HandleAsync(
        [FromBody] TutorChatQuery request,
        [FromServices] IQueryHandler<TutorChatQuery, Result<TutorChatResponse>> handler,
        CancellationToken cancellationToken)
    {
        var result = await handler.HandleAsync(request, cancellationToken);
        return result.ToHttpResult();
    }
}
