using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TutorMatch.Api.Features.Chat;
using TutorMatch.Api.Infrastructure.Persistence;

namespace TutorMatch.Api.Features.SemanticSearch.Services;

public sealed record ModelReadinessStatus(string Name, bool Ready);

public sealed record EmbeddingCoverageStatus(int TutorsWithEmbeddings, int TutorsTotal);

public sealed record AiHealthStatus(
    string Status,
    bool OllamaReachable,
    ModelReadinessStatus EmbeddingModel,
    ModelReadinessStatus ChatModel,
    EmbeddingCoverageStatus Embeddings);

/// <summary>
/// Probes the configured Ollama container (<c>/api/tags</c>) and checks database embedding coverage
/// so operators can verify AI readiness via <c>GET /health/ai</c>.
/// </summary>
public sealed class OllamaHealthService
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(3);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly TutorMatchDbContext _dbContext;
    private readonly OllamaOptions _ollamaOptions;
    private readonly TutorChatOptions _chatOptions;

    public OllamaHealthService(
        IHttpClientFactory httpClientFactory,
        TutorMatchDbContext dbContext,
        IOptions<OllamaOptions> ollamaOptions,
        IOptions<TutorChatOptions> chatOptions)
    {
        _httpClientFactory = httpClientFactory ?? throw new ArgumentNullException(nameof(httpClientFactory));
        _dbContext = dbContext ?? throw new ArgumentNullException(nameof(dbContext));
        _ollamaOptions = ollamaOptions?.Value ?? new OllamaOptions();
        _chatOptions = chatOptions?.Value ?? new TutorChatOptions();
    }

    public async Task<AiHealthStatus> CheckAsync(CancellationToken cancellationToken = default)
    {
        var embeddingModelName = string.IsNullOrWhiteSpace(_ollamaOptions.Model) ? "bge-m3" : _ollamaOptions.Model.Trim();
        var chatModelName = string.IsNullOrWhiteSpace(_chatOptions.Model) ? "qwen3:4b-instruct" : _chatOptions.Model.Trim();

        var (reachable, installedModels) = await ProbeInstalledModelsAsync(cancellationToken);

        var embeddingReady = reachable && IsModelInstalled(installedModels, embeddingModelName);
        var chatReady = reachable && IsModelInstalled(installedModels, chatModelName);

        var tutorsTotal = await _dbContext.Tutors.AsNoTracking().CountAsync(cancellationToken);
        var tutorsWithEmbeddings = await _dbContext.TutorEmbeddings.AsNoTracking().CountAsync(cancellationToken);

        var isReady = reachable && embeddingReady && chatReady;

        return new AiHealthStatus(
            Status: isReady ? "ready" : "degraded",
            OllamaReachable: reachable,
            EmbeddingModel: new ModelReadinessStatus(embeddingModelName, embeddingReady),
            ChatModel: new ModelReadinessStatus(chatModelName, chatReady),
            Embeddings: new EmbeddingCoverageStatus(tutorsWithEmbeddings, tutorsTotal));
    }

    public static bool IsModelInstalled(IEnumerable<string> installedModels, string expectedModel)
    {
        if (string.IsNullOrWhiteSpace(expectedModel))
        {
            return false;
        }

        var normalizedExpected = expectedModel.Trim();
        var hasExplicitTag = normalizedExpected.Contains(':', StringComparison.Ordinal);

        foreach (var rawName in installedModels)
        {
            if (string.IsNullOrWhiteSpace(rawName))
            {
                continue;
            }

            var name = rawName.Trim();
            if (string.Equals(name, normalizedExpected, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // Ollama reports untagged pulls such as "bge-m3" as "bge-m3:latest" in /api/tags.
            if (!hasExplicitTag &&
                string.Equals(name, $"{normalizedExpected}:latest", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private async Task<(bool Reachable, List<string> Models)> ProbeInstalledModelsAsync(CancellationToken cancellationToken)
    {
        try
        {
            var baseUrl = string.IsNullOrWhiteSpace(_ollamaOptions.BaseUrl)
                ? "http://localhost:11434"
                : _ollamaOptions.BaseUrl.TrimEnd('/');

            var client = _httpClientFactory.CreateClient(OllamaClient.HttpClientName);
            using var timeoutCts = new CancellationTokenSource(ProbeTimeout);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            var response = await client.GetAsync($"{baseUrl}/api/tags", linkedCts.Token);
            if (!response.IsSuccessStatusCode)
            {
                return (false, []);
            }

            var payload = await response.Content.ReadFromJsonAsync<OllamaTagsResponse>(cancellationToken: linkedCts.Token);
            var models = payload?.Models?
                .Select(m => m.Name)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .Select(n => n!)
                .ToList() ?? [];

            return (true, models);
        }
        catch (Exception)
        {
            return (false, []);
        }
    }

    private sealed class OllamaTagsResponse
    {
        [JsonPropertyName("models")]
        public List<OllamaTagEntry>? Models { get; set; }
    }

    private sealed class OllamaTagEntry
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }
    }
}
