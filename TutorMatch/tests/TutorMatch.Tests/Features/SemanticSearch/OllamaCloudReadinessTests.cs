using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TutorMatch.Api.Domain.Tutors;
using TutorMatch.Api.Features.Chat;
using TutorMatch.Api.Features.SemanticSearch.Notifications;
using TutorMatch.Api.Features.SemanticSearch.Services;
using TutorMatch.Api.Infrastructure.Persistence;
using Xunit;

namespace TutorMatch.Tests.Features.SemanticSearch;

public class OllamaCloudReadinessTests
{
    private sealed class StubHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }

    private sealed class StubHttpClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class SequenceOllamaClient(params float[]?[] responses) : IOllamaClient
    {
        private int _index;
        public int Calls { get; private set; }

        public Task<float[]?> GenerateEmbeddingAsync(string text, CancellationToken cancellationToken = default)
        {
            Calls++;
            var idx = Math.Min(_index++, responses.Length - 1);
            return Task.FromResult(responses[idx]);
        }
    }

    private static (SqliteConnection Connection, TutorMatchDbContext Db) CreateSqliteDb()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        var db = new TutorMatchDbContext(new DbContextOptionsBuilder<TutorMatchDbContext>().UseSqlite(connection).Options);
        db.Database.Migrate();
        return (connection, db);
    }

    [Fact]
    public async Task Given_ollamaHasBothModelsAndEmbeddings_When_checkingAiHealth_Then_returnsReady()
    {
        var (connection, db) = CreateSqliteDb();
        using (connection)
        using (db)
        {
            var tutor = new Tutor("Elena", "elena@tutormatch.ro", "C# and .NET mentor", 80m);
            db.Tutors.Add(tutor);
            db.TutorEmbeddings.Add(new TutorEmbedding(tutor.Id, VectorMath.Serialize([0.1f, 0.2f])));
            await db.SaveChangesAsync();

            var tagsJson = """{"models":[{"name":"bge-m3:latest"},{"name":"qwen3:4b-instruct"}]}""";
            var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(tagsJson, Encoding.UTF8, "application/json")
            });

            var service = new OllamaHealthService(
                new StubHttpClientFactory(new HttpClient(handler)),
                db,
                Options.Create(new OllamaOptions { BaseUrl = "http://tutormatch-ollama", Model = "bge-m3" }),
                Options.Create(new TutorChatOptions { BaseUrl = "http://tutormatch-ollama/v1", Model = "qwen3:4b-instruct" }));

            var status = await service.CheckAsync();

            status.Status.Should().Be("ready");
            status.OllamaReachable.Should().BeTrue();
            status.EmbeddingModel.Should().Be(new ModelReadinessStatus("bge-m3", true));
            status.ChatModel.Should().Be(new ModelReadinessStatus("qwen3:4b-instruct", true));
            status.Embeddings.Should().Be(new EmbeddingCoverageStatus(1, 1));
        }
    }

    [Fact]
    public async Task Given_onlyEmbeddingModelPulled_When_checkingAiHealth_Then_returnsDegradedWithPartialReadiness()
    {
        var (connection, db) = CreateSqliteDb();
        using (connection)
        using (db)
        {
            var tagsJson = """{"models":[{"name":"bge-m3:latest"}]}""";
            var handler = new StubHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(tagsJson, Encoding.UTF8, "application/json")
            });

            var service = new OllamaHealthService(
                new StubHttpClientFactory(new HttpClient(handler)),
                db,
                Options.Create(new OllamaOptions { Model = "bge-m3" }),
                Options.Create(new TutorChatOptions { Model = "qwen3:4b-instruct" }));

            var status = await service.CheckAsync();

            status.Status.Should().Be("degraded");
            status.OllamaReachable.Should().BeTrue();
            status.EmbeddingModel.Ready.Should().BeTrue();
            status.ChatModel.Ready.Should().BeFalse();
        }
    }

    [Fact]
    public async Task Given_ollamaUnreachable_When_checkingAiHealth_Then_returnsDegradedWithoutThrowing()
    {
        var (connection, db) = CreateSqliteDb();
        using (connection)
        using (db)
        {
            var handler = new StubHttpHandler(_ => throw new HttpRequestException("Connection refused"));

            var service = new OllamaHealthService(
                new StubHttpClientFactory(new HttpClient(handler)),
                db,
                Options.Create(new OllamaOptions()),
                Options.Create(new TutorChatOptions()));

            var status = await service.CheckAsync();

            status.Status.Should().Be("degraded");
            status.OllamaReachable.Should().BeFalse();
            status.EmbeddingModel.Ready.Should().BeFalse();
            status.ChatModel.Ready.Should().BeFalse();
        }
    }

    [Theory]
    [InlineData("bge-m3", "bge-m3:latest", true)]
    [InlineData("bge-m3", "BGE-M3", true)]
    [InlineData("qwen3:4b-instruct", "qwen3:4b-instruct", true)]
    [InlineData("qwen3:4b-instruct", "qwen3:latest", false)]
    [InlineData("", "bge-m3:latest", false)]
    public void Given_installedTag_When_checkingIsModelInstalled_Then_matchesExpectedRules(
        string expected,
        string installed,
        bool shouldMatch)
    {
        OllamaHealthService.IsModelInstalled([installed], expected).Should().Be(shouldMatch);
    }

    [Theory]
    [InlineData("http://tutormatch-ollama/v1")]
    [InlineData("http://tutormatch-ollama.internal.ambitiousmushroom-17579777.austriaeast.azurecontainerapps.io/v1")]
    public void Given_internalAzureContainerAppsUrl_When_validatingTutorChatOptions_Then_passesValidation(string url)
    {
        var options = new TutorChatOptions
        {
            BaseUrl = url,
            Model = "qwen3:4b-instruct",
            ApiKey = "ollama",
            TimeoutSeconds = 120
        };

        var results = new List<ValidationResult>();
        var isValid = Validator.TryValidateObject(options, new ValidationContext(options), results, validateAllProperties: true);

        isValid.Should().BeTrue();
        results.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_tutorsWithoutEmbeddings_When_backfillRunsWithRetry_Then_populatesMissingVectorsSequentially()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        // First call simulates Ollama still warming up (returns null); next calls succeed.
        var ollama = new SequenceOllamaClient(null, [0.5f, 0.5f], [0.7f, 0.3f]);

        var services = new ServiceCollection();
        services.AddDbContext<TutorMatchDbContext>(o => o.UseSqlite(connection));
        services.AddSingleton<IOllamaClient>(ollama);
        services.AddSingleton(new TutorEmbeddingWriteLock());
        services.AddScoped<TutorSavedNotificationHandler>();
        using var provider = services.BuildServiceProvider();

        using (var seedScope = provider.CreateScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();
            db.Database.Migrate();
            var tutor1 = new Tutor("Andrei", "andrei@tutormatch.ro", "Algorithms tutor", 70m);
            var tutor2 = new Tutor("Maria", "maria@tutormatch.ro", "SQL tutor", 75m);
            db.Tutors.AddRange(tutor1, tutor2);
            await db.SaveChangesAsync();
        }

        var backfill = new EmbeddingBackfillBackgroundService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new OllamaOptions
            {
                BackfillMissingEmbeddingsOnStartup = true,
                BackfillMaxAttempts = 3,
                BackfillRetryDelaySeconds = 1
            }));

        await backfill.StartAsync(CancellationToken.None);
        if (backfill.ExecuteTask is not null)
        {
            await backfill.ExecuteTask;
        }
        await backfill.StopAsync(CancellationToken.None);

        using var verifyScope = provider.CreateScope();
        var verifyDb = verifyScope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();
        var embeddedCount = await verifyDb.TutorEmbeddings.CountAsync();

        embeddedCount.Should().Be(2);
        ollama.Calls.Should().Be(3); // pass 1: tutor1 fails (null), tutor2 succeeds; pass 2: tutor1 succeeds
    }

    [Fact]
    public async Task Given_backfillDisabled_When_backgroundServiceStarts_Then_skipsAllWork()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var ollama = new SequenceOllamaClient([1f]);
        var services = new ServiceCollection();
        services.AddDbContext<TutorMatchDbContext>(o => o.UseSqlite(connection));
        services.AddSingleton<IOllamaClient>(ollama);
        services.AddScoped<TutorSavedNotificationHandler>();
        using var provider = services.BuildServiceProvider();

        var backfill = new EmbeddingBackfillBackgroundService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new OllamaOptions { BackfillMissingEmbeddingsOnStartup = false }));

        await backfill.StartAsync(CancellationToken.None);
        if (backfill.ExecuteTask is not null)
        {
            await backfill.ExecuteTask;
        }
        await backfill.StopAsync(CancellationToken.None);

        ollama.Calls.Should().Be(0);
    }

    [Fact]
    public async Task Given_runningApi_When_callingHealthAiEndpoint_Then_returnsStructuredAiDiagnostics()
    {
        using var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<TutorMatchDbContext>));
                if (descriptor != null) services.Remove(descriptor);

                services.AddDbContext<TutorMatchDbContext>(options => options.UseSqlite(connection));
            });
        });

        using var client = factory.CreateClient();
        var response = await client.GetAsync("/health/ai");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        json.TryGetProperty("status", out _).Should().BeTrue();
        json.TryGetProperty("ollamaReachable", out _).Should().BeTrue();
        json.TryGetProperty("embeddingModel", out _).Should().BeTrue();
        json.TryGetProperty("chatModel", out _).Should().BeTrue();
        json.TryGetProperty("embeddings", out _).Should().BeTrue();
    }

    [Fact]
    public async Task Given_splitEmbedAndChatContainersWithBearerKey_When_checkingAiHealth_Then_probesBothHostsWithAuthHeader()
    {
        var (connection, db) = CreateSqliteDb();
        using (connection)
        using (db)
        {
            var seenRequests = new List<(string Url, string? Auth)>();
            var handler = new StubHttpHandler(req =>
            {
                seenRequests.Add((req.RequestUri!.ToString(), req.Headers.Authorization?.ToString()));
                var json = req.RequestUri.Host.Contains("embed", StringComparison.OrdinalIgnoreCase)
                    ? """{"models":[{"name":"bge-m3:latest"}]}"""
                    : """{"models":[{"name":"qwen3:4b-instruct"}]}""";
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json")
                };
            });

            var service = new OllamaHealthService(
                new StubHttpClientFactory(new HttpClient(handler)),
                db,
                Options.Create(new OllamaOptions
                {
                    BaseUrl = "https://tutormatch-ollama-embed.example.io",
                    Model = "bge-m3",
                    ApiKey = "secret-ai-token"
                }),
                Options.Create(new TutorChatOptions
                {
                    BaseUrl = "https://tutormatch-ollama.example.io/v1",
                    Model = "qwen3:4b-instruct",
                    ApiKey = "secret-ai-token"
                }));

            var status = await service.CheckAsync();

            status.Status.Should().Be("ready");
            status.OllamaReachable.Should().BeTrue();
            status.EmbeddingModel.Ready.Should().BeTrue();
            status.ChatModel.Ready.Should().BeTrue();
            seenRequests.Should().HaveCount(2);
            seenRequests.Should().Contain(("https://tutormatch-ollama-embed.example.io/api/tags", "Bearer secret-ai-token"));
            seenRequests.Should().Contain(("https://tutormatch-ollama.example.io/api/tags", "Bearer secret-ai-token"));
        }
    }

    [Fact]
    public async Task Given_ollamaApiKeyConfigured_When_generatingEmbedding_Then_sendsBearerAuthorizationHeader()
    {
        string? capturedAuth = null;
        var handler = new StubHttpHandler(req =>
        {
            capturedAuth = req.Headers.Authorization?.ToString();
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"embeddings":[[0.25,0.75]]}""", Encoding.UTF8, "application/json")
            };
        });

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Ollama:BaseUrl"] = "https://tutormatch-ollama-embed.example.io",
                ["Ollama:Model"] = "bge-m3",
                ["Ollama:ApiKey"] = "top-secret-embed-key"
            })
            .Build();

        var client = new OllamaClient(new StubHttpClientFactory(new HttpClient(handler)), config);
        var vector = await client.GenerateEmbeddingAsync("pointers in C");

        vector.Should().Equal(0.25f, 0.75f);
        capturedAuth.Should().Be("Bearer top-secret-embed-key");
    }
}
