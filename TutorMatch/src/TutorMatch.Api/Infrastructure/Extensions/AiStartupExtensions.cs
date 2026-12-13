using System.Diagnostics.CodeAnalysis;
using TutorMatch.Api.Features.SemanticSearch.Notifications;

namespace TutorMatch.Api.Infrastructure.Extensions;

[ExcludeFromCodeCoverage]
public static class AiStartupExtensions
{
    public static WebApplication RegisterAiSubscribers(this WebApplication app)
    {
        // Register in-process subscriber for AI embedding generation.
        // Unsubscribe on shutdown so stopped hosts (e.g. test servers) stop receiving notifications.
        // Missing embeddings on startup are backfilled sequentially with retries by EmbeddingBackfillBackgroundService.
        var embeddingSubscription = TutorSavedNotificationHandler.RegisterSubscriber(
            app.Services.GetRequiredService<IServiceScopeFactory>());
        app.Lifetime.ApplicationStopping.Register(embeddingSubscription.Dispose);

        return app;
    }
}
