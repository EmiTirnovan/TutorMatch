using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using TutorMatch.Api.Infrastructure.Extensions;
using TutorMatch.Api.Infrastructure.Persistence;
using TutorMatch.Api.Infrastructure.Security;
using Xunit;

namespace TutorMatch.Tests.Infrastructure.Extensions;

public class StartupExtensionsTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public StartupExtensionsTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<TutorMatchDbContext>));
                if (descriptor != null) services.Remove(descriptor);

                services.AddDbContext<TutorMatchDbContext>(options => options.UseSqlite(_connection));
            });
        });

        using var scope = _factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<TutorMatchDbContext>().Database.EnsureCreated();

        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public void Given_DefaultDevSecretInProduction_When_ValidatingJwtSecret_Then_ThrowsInvalidOperationException()
    {
        var options = new JwtOptions();
        var prodEnv = new StubHostEnvironment("Production");

        Action act = () => AuthenticationExtensions.ValidateJwtSecret(options, prodEnv);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Given_ShortSecretInProduction_When_ValidatingJwtSecret_Then_ThrowsInvalidOperationException()
    {
        var options = new JwtOptions { SecretKey = "too-short-secret" };
        var prodEnv = new StubHostEnvironment("Production");

        Action act = () => AuthenticationExtensions.ValidateJwtSecret(options, prodEnv);

        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Given_StrongSecretInProduction_When_ValidatingJwtSecret_Then_Succeeds()
    {
        var options = new JwtOptions { SecretKey = "A_Very_Strong_Production_Secret_Key_With_More_Than_32_Bytes!" };
        var prodEnv = new StubHostEnvironment("Production");

        Action act = () => AuthenticationExtensions.ValidateJwtSecret(options, prodEnv);

        act.Should().NotThrow();
    }

    [Fact]
    public void Given_DefaultSecretInDevelopment_When_ValidatingJwtSecret_Then_Succeeds()
    {
        var options = new JwtOptions();
        var devEnv = new StubHostEnvironment("Development");

        Action act = () => AuthenticationExtensions.ValidateJwtSecret(options, devEnv);

        act.Should().NotThrow();
    }

    [Fact]
    public async Task Given_RunningApp_When_CallingHealthEndpoints_Then_ReturnsHealthyAndReady()
    {
        var healthResponse = await _client.GetAsync("/health");
        healthResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var healthBody = await healthResponse.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        healthBody!["status"].Should().Be("healthy");

        var readyResponse = await _client.GetAsync("/health/ready");
        readyResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var readyBody = await readyResponse.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        readyBody!["status"].Should().Be("ready");
    }

    [Fact]
    public async Task Given_RunningApp_When_RequestingAnyEndpoint_Then_SecurityHeadersArePresent()
    {
        var response = await _client.GetAsync("/health");

        response.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");
        response.Headers.GetValues("X-Frame-Options").Should().Contain("DENY");
        response.Headers.GetValues("Referrer-Policy").Should().Contain("strict-origin-when-cross-origin");
        response.Headers.GetValues("Permissions-Policy").Should().Contain("geolocation=(self), microphone=(), camera=()");
        response.Headers.GetValues("Cross-Origin-Opener-Policy").Should().Contain("same-origin-allow-popups");
    }

    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "TutorMatch.Tests";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
