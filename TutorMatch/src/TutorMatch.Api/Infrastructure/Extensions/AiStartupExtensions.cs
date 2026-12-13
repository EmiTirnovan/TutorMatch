using System.Diagnostics.CodeAnalysis;
using TutorMatch.Api.Domain.Tutors.Events;
using TutorMatch.Api.Features.SemanticSearch.Notifications;
using TutorMatch.Api.Infrastructure.Persistence;

namespace TutorMatch.Api.Infrastructure.Extensions;

[ExcludeFromCodeCoverage]
public static class AiStartupExtensions
{
    public static WebApplication RegisterAiSubscribers(this WebApplication app)
    {
        // Register in-process subscriber for AI embedding generation.
        // Unsubscribe on shutdown so stopped hosts (e.g. test servers) stop receiving notifications.
        var embeddingSubscription = TutorSavedNotificationHandler.RegisterSubscriber(
            app.Services.GetRequiredService<IServiceScopeFactory>());
        app.Lifetime.ApplicationStopping.Register(embeddingSubscription.Dispose);

        // Tutors saved while Ollama was off never got an embedding, so semantic search and the chat cannot find them.
        // Only the launch profiles turn this on: test hosts share one in-memory database and must not get background writes.
        if (app.Configuration.GetValue<bool>("Ollama:BackfillMissingEmbeddingsOnStartup"))
        {
            BackfillMissingEmbeddings(app.Services);
        }

        return app;
    }

    private static void BackfillMissingEmbeddings(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();
        var tutorsWithoutEmbedding = dbContext.Tutors
            .Where(t => !dbContext.TutorEmbeddings.Any(e => e.TutorId == t.Id))
            .Select(t => t.Id)
            .ToList();

        foreach (var tutorId in tutorsWithoutEmbedding)
        {
            TutorSavedNotification.Publish(new TutorSavedNotification(tutorId, string.Empty, []));
        }
    }
}
