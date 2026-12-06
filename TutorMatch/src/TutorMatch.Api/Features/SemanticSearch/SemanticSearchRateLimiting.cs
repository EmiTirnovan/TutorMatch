using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;

namespace TutorMatch.Api.Features.SemanticSearch;

// Rate limiter registration is bootstrapping glue and is excluded from unit-test coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class SemanticSearchRateLimiting
{
    public const string PolicyName = "semantic-search";
    public const string AuthPolicyName = "auth";
    public const int PermitLimit = 15;
    public const int AuthPermitLimit = 30;
    public const string RejectionCode = "SemanticSearch.RateLimited";
    public const string RejectionDescription =
        "Prea multe cautari semantice intr-un minut. Incearca din nou peste cateva secunde.";

    public static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Limits /semantic-search to 15 requests per client IP per sliding minute (no queueing),
    /// and /api/auth/* endpoints to 30 requests per client IP per sliding minute to mitigate brute-force attacks.
    /// Rejected requests get HTTP 429 with a Retry-After header and a { code, description } body.
    /// </summary>
    public static IServiceCollection AddSemanticSearchRateLimiting(this IServiceCollection services)
    {
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, cancellationToken) =>
            {
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                {
                    context.HttpContext.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
                }

                var isAuthRequest = context.HttpContext.Request.Path.StartsWithSegments("/api/auth");
                var code = isAuthRequest ? "Auth.RateLimited" : RejectionCode;
                var description = isAuthRequest
                    ? "Prea multe incercari de autentificare intr-un minut. Incearca din nou peste cateva secunde."
                    : RejectionDescription;

                await context.HttpContext.Response.WriteAsJsonAsync(
                    new { Code = code, Description = description },
                    cancellationToken);
            };

            options.AddPolicy(PolicyName, httpContext =>
                RateLimitPartition.GetSlidingWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "anonymous",
                    factory: _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = PermitLimit,
                        Window = Window,
                        SegmentsPerWindow = 6,
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));

            options.AddPolicy(AuthPolicyName, httpContext =>
            {
                // Do not rate-limit in-memory TestServer integration tests that share no RemoteIpAddress.
                if (httpContext.Connection.RemoteIpAddress is null)
                {
                    return RateLimitPartition.GetNoLimiter("test-host");
                }

                return RateLimitPartition.GetSlidingWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress.ToString(),
                    factory: _ => new SlidingWindowRateLimiterOptions
                    {
                        PermitLimit = AuthPermitLimit,
                        Window = Window,
                        SegmentsPerWindow = 6,
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });
        });

        return services;
    }
}
