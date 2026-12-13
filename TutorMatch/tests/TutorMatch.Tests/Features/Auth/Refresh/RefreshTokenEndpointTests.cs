using System.Data.Common;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Auth;
using TutorMatch.Api.Features.Auth.Login;
using TutorMatch.Api.Features.Auth.Refresh;
using TutorMatch.Api.Infrastructure.Persistence;
using TutorMatch.Api.Infrastructure.Security;
using Xunit;

namespace TutorMatch.Tests.Features.Auth.Refresh;

public class RefreshTokenEndpointTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly DbConnection _connection;
    private readonly User _testUser;

    public RefreshTokenEndpointTests()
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
        _testUser = new User(
            Guid.NewGuid(),
            "refresh.endpoint@tutormatch.ro",
            passwordHasher.HashPassword("RefreshSecret123!"),
            "Refresh Endpoint User",
            "Student");
        db.Users.Add(_testUser);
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
    public async Task Given_ValidRefreshToken_When_Refreshing_Then_RotatesTokenAndIssuesWorkingJwt()
    {
        var loginResponse = await _client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("refresh.endpoint@tutormatch.ro", "RefreshSecret123!"));
        loginResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var loginAuth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();
        loginAuth!.RefreshToken.Should().NotBeNullOrWhiteSpace();

        var refreshResponse = await _client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshTokenRequest(loginAuth.RefreshToken));

        refreshResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var refreshedAuth = await refreshResponse.Content.ReadFromJsonAsync<AuthResponse>();
        refreshedAuth.Should().NotBeNull();
        refreshedAuth!.Token.Should().NotBeNullOrWhiteSpace();
        refreshedAuth.RefreshToken.Should().NotBeNullOrWhiteSpace();
        refreshedAuth.RefreshToken.Should().NotBe(loginAuth.RefreshToken);
        refreshedAuth.UserId.Should().Be(_testUser.Id);

        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        meRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", refreshedAuth.Token);
        var meResponse = await _client.SendAsync(meRequest);
        meResponse.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Given_RotatedRefreshToken_When_Reused_Then_Returns401AndRevokesReplacementToken()
    {
        var loginResponse = await _client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("refresh.endpoint@tutormatch.ro", "RefreshSecret123!"));
        var loginAuth = await loginResponse.Content.ReadFromJsonAsync<AuthResponse>();

        var firstRefresh = await _client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshTokenRequest(loginAuth!.RefreshToken));
        firstRefresh.StatusCode.Should().Be(HttpStatusCode.OK);
        var rotatedAuth = await firstRefresh.Content.ReadFromJsonAsync<AuthResponse>();

        var replayResponse = await _client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshTokenRequest(loginAuth.RefreshToken));
        var replacementResponse = await _client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshTokenRequest(rotatedAuth!.RefreshToken));

        replayResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        replacementResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_ExpiredRefreshToken_When_Refreshing_Then_Returns401Unauthorized()
    {
        const string rawExpiredToken = "expired-raw-refresh-token-value";
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();
            var generator = scope.ServiceProvider.GetRequiredService<IRefreshTokenGenerator>();
            var createdAt = DateTime.UtcNow.AddDays(-10);
            var expiredEntity = new RefreshToken(
                Guid.NewGuid(),
                _testUser.Id,
                generator.HashToken(rawExpiredToken),
                createdAt,
                createdAt.AddDays(7));
            db.RefreshTokens.Add(expiredEntity);
            db.SaveChanges();
        }

        var response = await _client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshTokenRequest(rawExpiredToken));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_UnknownRefreshToken_When_Refreshing_Then_Returns401Unauthorized()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshTokenRequest("completely-unknown-token"));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_EmptyRefreshToken_When_Refreshing_Then_Returns400BadRequest()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/auth/refresh",
            new RefreshTokenRequest(""));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
