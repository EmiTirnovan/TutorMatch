using System.Net.Http.Headers;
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
/// Probes the configured Ollama endpoint(s) (<c>/api/tags</c>) and checks database embedding coverage
/// so operators can verify AI readiness via <c>GET /health/ai</c>. Supports both single-container
/// deployments and split embedding/chat containers (e.g. Azure Container Apps Express).
/// </summary>
public sealed class OllamaHealthService
{
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(5);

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

        var embedBaseUrl = NormalizeBaseUrl(_ollamaOptions.BaseUrl);
        var chatBaseUrl = NormalizeChatRootUrl(_chatOptions.BaseUrl);

        var (embedReachable, embedModels) = await ProbeInstalledModelsAsync(embedBaseUrl, _ollamaOptions.ApiKey, cancellationToken);

        bool chatReachable;
        List<string> chatModels;
        if (string.Equals(embedBaseUrl, chatBaseUrl, StringComparison.OrdinalIgnoreCase))
        {
            chatReachable = embedReachable;
            chatModels = embedModels;
        }
        else
        {
            (chatReachable, chatModels) = await ProbeInstalledModelsAsync(chatBaseUrl, _chatOptions.ApiKey, cancellationToken);
        }

        var embeddingReady = embedReachable && IsModelInstalled(embedModels, embeddingModelName);
        var chatReady = chatReachable && IsModelInstalled(chatModels, chatModelName);

        var tutorsTotal = await _dbContext.Tutors.AsNoTracking().CountAsync(cancellationToken);
        var tutorsWithEmbeddings = await _dbContext.TutorEmbeddings.AsNoTracking().CountAsync(cancellationToken);

        var reachable = embedReachable && chatReachable;
        var isReady = reachable && embeddingReady && chatReady;

        return new AiHealthStatus(
            Status: isReady ? "ready" : "degraded",
            OllamaReachable: reachable,
            EmbeddingModel: new ModelReadinessStatus(embeddingModelName, embeddingReady),
            ChatModel: new ModelReadinessStatus(chatModelName, chatReady),
            Embeddings: new EmbeddingCoverageStatus(tutorsWithEmbeddings, tutorsTotal));
    }

    public static string NormalizeBaseUrl(string? rawBaseUrl) =>
        string.IsNullOrWhiteSpace(rawBaseUrl)
            ? "http://localhost:11434"
            : rawBaseUrl.Trim().TrimEnd('/');

    public static string NormalizeChatRootUrl(string? rawChatBaseUrl)
    {
        var normalized = NormalizeBaseUrl(rawChatBaseUrl);
        if (normalized.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
        {
            return normalized[..^3];
        }

        return normalized;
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

    private async Task<(bool Reachable, List<string> Models)> ProbeInstalledModelsAsync(
        string baseUrl,
        string? apiKey,
        CancellationToken cancellationToken)
    {
        try
        {
            var client = _httpClientFactory.CreateClient(OllamaClient.HttpClientName);
            using var timeoutCts = new CancellationTokenSource(ProbeTimeout);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);

            using var request = new HttpRequestMessage(HttpMethod.Get, $"{baseUrl}/api/tags");
            if (!string.IsNullOrWhiteSpace(apiKey) && !string.Equals(apiKey.Trim(), "ollama", StringComparison.OrdinalIgnoreCase))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
            }

            using var response = await client.SendAsync(request, linkedCts.Token);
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
