using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace TutorMatch.Api.Features.Chat;

// Rate limiter registration is bootstrapping glue and is excluded from unit-test coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class TutorChatRateLimiting
{
    public const string PolicyName = "tutor-chat";
    public const int PermitLimit = 10;

    /// <summary>
    /// Each chat message can run the model several times, so it gets a tighter limit than semantic search:
    /// 10 messages per client IP per sliding minute. Uses the 429 handler set up by AddSemanticSearchRateLimiting.
    /// </summary>
    public static IServiceCollection AddTutorChatRateLimiting(this IServiceCollection services)
    {
        services.Configure<RateLimiterOptions>(options =>
            options.AddPolicy(PolicyName, httpContext =>
                RateLimitPartition.GetSlidingWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
                    factory: _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = PermitLimit,
                        Window = TimeSpan.FromMinutes(1),
                        SegmentsPerWindow = 6,
                        QueueLimit = 0,
                        AutoReplenishment = true
                    })));

        return services;
    }
}
