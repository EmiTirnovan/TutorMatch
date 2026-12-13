using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using TutorMatch.Api.Features;
using TutorMatch.Api.Features.Chat;
using TutorMatch.Api.Features.SemanticSearch;
using TutorMatch.Api.Infrastructure;
using TutorMatch.Api.Infrastructure.Cloud;
using TutorMatch.Api.Infrastructure.Extensions;

// Bootstrapping logic cannot be effectively unit-tested.
[ExcludeFromCodeCoverage]
public class Program
{
    public static void Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services
            .AddProblemDetails(options =>
            {
                options.CustomizeProblemDetails = context =>
                {
                    context.ProblemDetails.Instance ??= context.HttpContext.Request.Path;
                    context.ProblemDetails.Extensions["traceId"] =
                        Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
                };
            })
            .AddExceptionHandler<GlobalExceptionHandler>()
            .AddSwaggerConfiguration()
            .AddCorsPolicy(builder.Configuration)
            .AddJwtAuthentication(builder.Configuration, builder.Environment)
            .AddPersistence(builder.Configuration)
            .AddSingleton(TimeProvider.System)
            .AddCqrs()
            .AddMeetingService(builder.Configuration)
            .AddSemanticSearchRateLimiting()
            .AddTutorChatRateLimiting();

        var app = builder.Build();

        app.UseForwardedHeaders(AzureRuntimeConfiguration.CreateForwardedHeadersOptions());
        app.UseExceptionHandler();
        app.UseSecurityHeaders();
        app.UseCors();
        app.UseSpaFrontendIfPresent();
        app.UseRateLimiter();
        app.UseSwaggerInDevelopment();
        app.UseAuthentication();
        app.UseAuthorization();

        app.MapApiEndpoints();
        app.InitializeDatabase();
        app.RegisterAiSubscribers();

        app.Run();
    }
}
