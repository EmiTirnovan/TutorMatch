using System.Diagnostics.CodeAnalysis;
using TutorMatch.Api.Features.Admin;
using TutorMatch.Api.Features.Analytics;
using TutorMatch.Api.Features.Auth;
using TutorMatch.Api.Features.Chat;
using TutorMatch.Api.Features.Discovery;
using TutorMatch.Api.Features.SemanticSearch.Services;
using TutorMatch.Api.Features.Sessions;
using TutorMatch.Api.Features.Students;
using TutorMatch.Api.Features.Subjects;
using TutorMatch.Api.Features.Tutors;
using TutorMatch.Api.Infrastructure.Persistence;

namespace TutorMatch.Api.Infrastructure.Extensions;

[ExcludeFromCodeCoverage]
public static class EndpointMappingExtensions
{
    public static WebApplication UseSpaFrontendIfPresent(this WebApplication app)
    {
        if (HasSpaFrontend(app))
        {
            app.UseDefaultFiles();
            app.UseStaticFiles();
        }

        return app;
    }

    public static WebApplication MapApiEndpoints(this WebApplication app)
    {
        var hasSpaFrontend = HasSpaFrontend(app);

        if (!hasSpaFrontend)
        {
            app.MapGet("/", () => "TutorMatch API is running.").ExcludeFromDescription();
        }

        MapHealthEndpoints(app);

        app.MapAuthEndpoints();
        app.MapTutorEndpoints();
        app.MapSessionEndpoints();
        app.MapDiscoveryEndpoints();
        app.MapSubjectsEndpoints();
        app.MapStudentsEndpoints();
        app.MapTutorChatEndpoints();
        app.MapAnalyticsEndpoints();
        app.MapAdminEndpoints();

        if (hasSpaFrontend)
        {
            app.Map("/api/{**slug}", () => Results.NotFound()).ExcludeFromDescription();
            app.MapFallbackToFile("index.html");
        }

        return app;
    }

    private static bool HasSpaFrontend(WebApplication app) =>
        !string.IsNullOrEmpty(app.Environment.WebRootPath) &&
        File.Exists(Path.Combine(app.Environment.WebRootPath, "index.html"));

    private static void MapHealthEndpoints(WebApplication app)
    {
        app.MapGet("/health", () => Results.Ok(new { status = "healthy" }))
            .AllowAnonymous()
            .ExcludeFromDescription();

        app.MapGet("/health/ready", async (TutorMatchDbContext dbContext, CancellationToken cancellationToken) =>
            {
                var canConnect = await dbContext.Database.CanConnectAsync(cancellationToken);
                if (!canConnect)
                {
                    return Results.Problem(
                        title: "Database unavailable",
                        statusCode: StatusCodes.Status503ServiceUnavailable);
                }

                return Results.Ok(new
                {
                    status = "ready",
                    provider = dbContext.Database.ProviderName
                });
            })
            .AllowAnonymous()
            .ExcludeFromDescription();

        app.MapGet("/health/ai", async (OllamaHealthService aiHealth, CancellationToken cancellationToken) =>
            {
                var status = await aiHealth.CheckAsync(cancellationToken);
                return Results.Ok(status);
            })
            .AllowAnonymous()
            .ExcludeFromDescription();
    }
}
