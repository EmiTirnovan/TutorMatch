using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Auth;
using TutorMatch.Api.Features.Auth.Login;
using TutorMatch.Api.Features.Auth.Logout;
using TutorMatch.Api.Features.Auth.Refresh;
using TutorMatch.Api.Infrastructure.Persistence;
using Xunit;

namespace TutorMatch.Tests.Features.Auth.Logout;

public class LogoutEndpointTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly DbConnection _connection;

    public LogoutEndpointTests()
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
        var db = scope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();
        db.Database.EnsureCreated();

        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        db.Users.Add(new User(
            Guid.NewGuid(),
            "logout.endpoint@tutormatch.ro",
            passwordHasher.HashPassword("LogoutSecret123!"),
            "Logout Endpoint User",
            "Student"));
        db.SaveChanges();

        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task Given_ActiveSession_When_LoggingOut_Then_Returns204AndRevokesRefreshToken()
    {
        var loginResponse = await _client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("logout.endpoint@tutormatch.ro", "LogoutSecret123!"));
        var auth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();
        auth!.RefreshToken.Should().NotBeNullOrWhiteSpace();

        var logoutResponse = await _client.PostAsJsonAsync(
            "/api/auth/logout",
            new LogoutRequest(auth.RefreshToken));

        logoutResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        var refreshAfterLogout = await _client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshTokenRequest(auth.RefreshToken));
        refreshAfterLogout.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_UnknownRefreshToken_When_LoggingOut_Then_Returns204NoContent()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/auth/logout",
            new LogoutRequest("nonexistent-refresh-token"));

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Given_EmptyRefreshToken_When_LoggingOut_Then_Returns400BadRequest()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/auth/logout",
            new LogoutRequest(""));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
