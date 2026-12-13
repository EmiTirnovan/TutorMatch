using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Infrastructure.Extensions;
using TutorMatch.Api.Infrastructure.Persistence;
using TutorMatch.Tests.Common;
using Xunit;

namespace TutorMatch.Tests.Infrastructure.Extensions;

public class GlobalExceptionHandlerTests
{
    private const string SecretErrorDetail = "Sensitive internal SQL failure at 10.0.0.42; Password=super-secret";

    private sealed class ThrowingSessionRepository : ISessionRepository
    {
        public void Add(Session session) => throw new InvalidOperationException(SecretErrorDetail);
        public Session? GetById(Guid id) => throw new InvalidOperationException(SecretErrorDetail);
        public IReadOnlyList<Session> GetAll() => throw new InvalidOperationException(SecretErrorDetail);
        public IReadOnlyList<Session> GetByUserId(Guid userId) => throw new InvalidOperationException(SecretErrorDetail);
        public void Update(Session session) => throw new InvalidOperationException(SecretErrorDetail);
        public bool Delete(Guid id) => throw new InvalidOperationException(SecretErrorDetail);
    }

    private sealed class CapturingLogger<T> : ILogger<T>
    {
        public List<(LogLevel Level, Exception? Exception, string Message)> Entries { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Entries.Add((logLevel, exception, formatter(state, exception)));
        }
    }

    private sealed class FailingProblemDetailsService : IProblemDetailsService
    {
        public ValueTask WriteAsync(ProblemDetailsContext context) => ValueTask.CompletedTask;
        public ValueTask<bool> TryWriteAsync(ProblemDetailsContext context) => ValueTask.FromResult(false);
    }

    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "TutorMatch.Tests";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static (WebApplicationFactory<Program> Factory, SqliteConnection Connection) CreateFactory(string environment)
    {
        var connectionString = $"Data Source=global-exception-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        var connection = new SqliteConnection(connectionString);
        connection.Open();

        var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("Jwt:SecretKey", "Production_Test_Secret_Key_With_At_Least_32_Bytes_Length!");
            builder.ConfigureServices(services =>
            {
                var dbDescriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<TutorMatchDbContext>));
                if (dbDescriptor is not null)
                {
                    services.Remove(dbDescriptor);
                }

                services.AddDbContext<TutorMatchDbContext>(options => options.UseSqlite(connectionString));
                services.RemoveAll<ISessionRepository>();
                services.AddScoped<ISessionRepository, ThrowingSessionRepository>();
            });
        });

        using var scope = factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<TutorMatchDbContext>().Database.EnsureCreated();

        return (factory, connection);
    }

    [Fact]
    public async Task Given_UnhandledExceptionInProduction_When_CallingApiEndpoint_Then_ReturnsRfc7807ProblemDetailsWithoutInternalDetailsOrStackTrace()
    {
        var (factory, connection) = CreateFactory(Environments.Production);
        using var _ = connection;
        using var __ = factory;
        using var client = factory.CreateClient();
        client.AuthenticateAs(factory, Guid.NewGuid(), "Student");

        var response = await client.GetAsync("/api/sessions");
        var rawBody = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        using var json = JsonDocument.Parse(rawBody);
        var root = json.RootElement;
        root.GetProperty("status").GetInt32().Should().Be(StatusCodes.Status500InternalServerError);
        root.GetProperty("title").GetString().Should().Be("An unexpected error occurred.");
        root.GetProperty("type").GetString().Should().NotBeNullOrWhiteSpace();
        root.GetProperty("instance").GetString().Should().Be("/api/sessions");
        root.TryGetProperty("traceId", out var traceId).Should().BeTrue();
        traceId.GetString().Should().NotBeNullOrWhiteSpace();

        rawBody.Should().NotContain(SecretErrorDetail);
        rawBody.Should().NotContain("Password=super-secret");
        rawBody.Should().NotContain("InvalidOperationException");
        rawBody.Should().NotContain("ThrowingSessionRepository");
        rawBody.Should().NotContain("StackTrace");
    }

    [Fact]
    public async Task Given_UnhandledExceptionInDevelopment_When_CallingApiEndpoint_Then_ReturnsRfc7807ProblemDetailsWithTraceIdAndDetail()
    {
        var (factory, connection) = CreateFactory(Environments.Development);
        using var _ = connection;
        using var __ = factory;
        using var client = factory.CreateClient();
        client.AuthenticateAs(factory, Guid.NewGuid(), "Student");

        var response = await client.GetAsync("/api/sessions");
        var rawBody = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
        response.Content.Headers.ContentType?.MediaType.Should().Be("application/problem+json");

        using var json = JsonDocument.Parse(rawBody);
        var root = json.RootElement;
        root.GetProperty("status").GetInt32().Should().Be(StatusCodes.Status500InternalServerError);
        root.GetProperty("title").GetString().Should().Be("An unexpected error occurred.");
        root.GetProperty("detail").GetString().Should().Be(SecretErrorDetail);
        root.GetProperty("instance").GetString().Should().Be("/api/sessions");
        root.TryGetProperty("traceId", out var traceId).Should().BeTrue();
        traceId.GetString().Should().NotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Given_ProblemDetailsWriterReturnsFalse_When_HandlingException_Then_LogsErrorAndWritesFallbackProblemJson()
    {
        var logger = new CapturingLogger<GlobalExceptionHandler>();
        var handler = new GlobalExceptionHandler(
            logger,
            new FailingProblemDetailsService(),
            new StubHostEnvironment(Environments.Production));

        var httpContext = new DefaultHttpContext
        {
            TraceIdentifier = "trace-12345"
        };
        httpContext.Request.Method = HttpMethods.Get;
        httpContext.Request.Path = "/api/v2/sessions";
        httpContext.Response.Body = new MemoryStream();

        var exception = new InvalidOperationException(SecretErrorDetail);

        var handled = await handler.TryHandleAsync(httpContext, exception, CancellationToken.None);

        handled.Should().BeTrue();
        httpContext.Response.StatusCode.Should().Be(StatusCodes.Status500InternalServerError);
        httpContext.Response.ContentType.Should().StartWith("application/problem+json");

        logger.Entries.Should().ContainSingle();
        logger.Entries[0].Level.Should().Be(LogLevel.Error);
        logger.Entries[0].Exception.Should().BeSameAs(exception);
        logger.Entries[0].Message.Should().Contain("/api/v2/sessions");
        logger.Entries[0].Message.Should().Contain("trace-12345");

        httpContext.Response.Body.Position = 0;
        using var reader = new StreamReader(httpContext.Response.Body);
        var body = await reader.ReadToEndAsync();
        using var json = JsonDocument.Parse(body);
        json.RootElement.GetProperty("status").GetInt32().Should().Be(500);
        json.RootElement.GetProperty("traceId").GetString().Should().Be("trace-12345");
        body.Should().NotContain(SecretErrorDetail);
    }
}
