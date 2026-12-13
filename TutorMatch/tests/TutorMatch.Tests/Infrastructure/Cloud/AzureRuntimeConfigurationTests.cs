using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TutorMatch.Api.Infrastructure.Cloud;
using TutorMatch.Api.Infrastructure.Persistence;
using Xunit;

namespace TutorMatch.Tests.Infrastructure.Cloud;

public class AzureRuntimeConfigurationTests
{
    [Fact]
    public void Given_DefaultCloudConfig_When_CreatingForwardedHeadersOptions_Then_TrustsAzureContainerAppsProxyWithBoundedLimit()
    {
        var options = AzureRuntimeConfiguration.CreateForwardedHeadersOptions();

        options.ForwardedHeaders.Should().Be(ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);
        options.ForwardLimit.Should().Be(AzureRuntimeConfiguration.DefaultForwardLimit);
        options.KnownIPNetworks.Should().BeEmpty();
        options.KnownProxies.Should().BeEmpty();
    }

    [Fact]
    public void Given_EmptyConfiguration_When_ResolvingAllowedOrigins_Then_ReturnsDefaultDevelopmentOrigins()
    {
        var config = new ConfigurationBuilder().Build();

        var origins = AzureRuntimeConfiguration.ResolveAllowedOrigins(config);

        origins.Should().BeEquivalentTo(AzureRuntimeConfiguration.DefaultDevelopmentOrigins);
    }

    [Fact]
    public void Given_CommaSeparatedAllowedOriginsEnvVar_When_ResolvingAllowedOrigins_Then_SplitsTrimsAndStripsTrailingSlashes()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["AllowedOrigins"] = " https://tutormatch-app.azurecontainerapps.io/ , https://tutormatch.ro/ ; https://TUTORMATCH.ro "
            })
            .Build();

        var origins = AzureRuntimeConfiguration.ResolveAllowedOrigins(config);

        origins.Should().Equal(
            "https://tutormatch-app.azurecontainerapps.io",
            "https://tutormatch.ro");
    }

    [Fact]
    public void Given_IndexedCorsAllowedOrigins_When_ResolvingAllowedOrigins_Then_ReadsCorsSectionFallback()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Cors:AllowedOrigins:0"] = "https://portal.tutormatch.ro/",
                ["Cors:AllowedOrigins:1"] = "https://staging.tutormatch.ro"
            })
            .Build();

        var origins = AzureRuntimeConfiguration.ResolveAllowedOrigins(config);

        origins.Should().Equal(
            "https://portal.tutormatch.ro",
            "https://staging.tutormatch.ro");
    }

    [Fact]
    public async Task Given_ForwardedHeadersMiddleware_When_RequestArrivesFromNonLoopbackProxy_Then_AppliesForwardedSchemeAndClientIp()
    {
        string? observedScheme = null;
        string? observedRemoteIp = null;

        using var host = await new HostBuilder()
            .ConfigureWebHost(webBuilder =>
            {
                webBuilder.UseTestServer();
                webBuilder.Configure(app =>
                {
                    app.UseForwardedHeaders(AzureRuntimeConfiguration.CreateForwardedHeadersOptions());
                    app.Run(context =>
                    {
                        observedScheme = context.Request.Scheme;
                        observedRemoteIp = context.Connection.RemoteIpAddress?.ToString();
                        return context.Response.WriteAsync("ok");
                    });
                });
            })
            .StartAsync();

        var server = host.GetTestServer();
        await server.SendAsync(context =>
        {
            context.Connection.RemoteIpAddress = IPAddress.Parse("100.100.0.10"); // ACA internal Envoy proxy IP
            context.Request.Scheme = "http";
            context.Request.Headers["X-Forwarded-Proto"] = "https";
            context.Request.Headers["X-Forwarded-For"] = "203.0.113.42";
        });

        observedScheme.Should().Be("https");
        observedRemoteIp.Should().Be("203.0.113.42");
    }

    [Fact]
    public async Task Given_RunningApi_When_CallingHealthAndReadinessEndpoints_Then_ReturnsHealthyAndReadyWithCloudSecurityHeaders()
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

        var healthResponse = await client.GetAsync("/health");
        healthResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        healthResponse.Headers.TryGetValues("Cross-Origin-Opener-Policy", out var coop).Should().BeTrue();
        coop.Should().Contain("same-origin-allow-popups");

        var readyResponse = await client.GetAsync("/health/ready");
        readyResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var payload = await readyResponse.Content.ReadFromJsonAsync<JsonElement>();
        payload.GetProperty("status").GetString().Should().Be("ready");
        payload.GetProperty("provider").GetString().Should().Contain("Sqlite");
    }
}
