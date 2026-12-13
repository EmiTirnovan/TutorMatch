using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TutorMatch.Api.Domain.Tutors.Events;
using TutorMatch.Api.Features.SemanticSearch.Services;
using TutorMatch.Api.Infrastructure.Persistence;

namespace TutorMatch.Api.Features.SemanticSearch.Notifications;

/// <summary>
/// Sequentially backfills embeddings for tutors missing a vector in <c>TutorEmbeddings</c>.
/// Retries with bounded backoff when Ollama is still warming up or pulling models on cloud startup,
/// avoiding a thundering herd of parallel embedding requests against CPU-bound containers.
/// </summary>
public sealed class EmbeddingBackfillBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<OllamaOptions> _options;
    private readonly ILogger<EmbeddingBackfillBackgroundService>? _logger;

    public EmbeddingBackfillBackgroundService(
        IServiceScopeFactory scopeFactory,
        IOptions<OllamaOptions> options,
        ILogger<EmbeddingBackfillBackgroundService>? logger = null)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var opts = _options.Value;
        if (!opts.BackfillMissingEmbeddingsOnStartup)
        {
            return;
        }

        var maxAttempts = Math.Max(1, opts.BackfillMaxAttempts);
        var baseDelaySeconds = Math.Max(1, opts.BackfillRetryDelaySeconds);

        for (var attempt = 1; attempt <= maxAttempts && !stoppingToken.IsCancellationRequested; attempt++)
        {
            var remaining = await RunBackfillPassAsync(stoppingToken);
            if (remaining == 0)
            {
                _logger?.LogInformation("Startup embedding backfill complete (attempt {Attempt}/{MaxAttempts}).", attempt, maxAttempts);
                return;
            }

            if (attempt == maxAttempts)
            {
                _logger?.LogWarning(
                    "Startup embedding backfill finished after {MaxAttempts} attempts with {Remaining} tutors still missing embeddings.",
                    maxAttempts,
                    remaining);
                return;
            }

            var delay = TimeSpan.FromSeconds(baseDelaySeconds * attempt);
            _logger?.LogInformation(
                "{Remaining} tutors still lack embeddings after backfill attempt {Attempt}/{MaxAttempts}; retrying in {DelaySeconds}s.",
                remaining,
                attempt,
                maxAttempts,
                delay.TotalSeconds);

            try
            {
                await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
        }
    }

    /// <summary>
    /// Runs a single sequential backfill pass and returns the number of tutors still missing an embedding afterward.
    /// </summary>
    public async Task<int> RunBackfillPassAsync(CancellationToken cancellationToken = default)
    {
        List<Guid> missingTutorIds;
        using (var queryScope = _scopeFactory.CreateScope())
        {
            var dbContext = queryScope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();
            missingTutorIds = await dbContext.Tutors
                .AsNoTracking()
                .Where(t => !dbContext.TutorEmbeddings.Any(e => e.TutorId == t.Id))
                .Select(t => t.Id)
                .ToListAsync(cancellationToken);
        }

        if (missingTutorIds.Count == 0)
        {
            return 0;
        }

        foreach (var tutorId in missingTutorIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            using var itemScope = _scopeFactory.CreateScope();
            var handler = itemScope.ServiceProvider.GetRequiredService<TutorSavedNotificationHandler>();
            await handler.HandleAsync(new TutorSavedNotification(tutorId, string.Empty, []), cancellationToken);
        }

        using var verifyScope = _scopeFactory.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();
        return await verifyDb.Tutors
            .AsNoTracking()
            .CountAsync(t => !verifyDb.TutorEmbeddings.Any(e => e.TutorId == t.Id), cancellationToken);
    }
}
