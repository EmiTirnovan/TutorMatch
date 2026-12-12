using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Api.Features.Auth;
using TutorMatch.Api.Features.Auth.Register;
using TutorMatch.Api.Infrastructure.Persistence;
using TutorMatch.Tests.Common;

namespace TutorMatch.Tests.Features.Tutors;

/// <summary>
/// Tutor profiles must only come from account registration (Tutor.Id == User.Id).
/// There must be no endpoint that creates a profile from an arbitrary name/email in the request body (MAJ-01).
/// </summary>
public class TutorCreationSecurityTests : IDisposable
{
    private static readonly object ForgedTutorBody = new
    {
        name = "Prof. Maria Ionescu",
        email = "maria.ionescu@victim.ro",
        bio = "Garantez nota 10 la orice examen.",
        hourlyRate = 5,
        subjects = new[] { "Matematica" }
    };

    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly DbConnection _connection;

    public TutorCreationSecurityTests()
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

    [Theory]
    [InlineData("/api/tutors")]
    [InlineData("/api/v1/tutors")]
    [InlineData("/api/v2/tutors")]
    public async Task Given_StudentToken_When_PostingTutor_Then_NoProfileIsCreated(string route)
    {
        _client.AuthenticateAs(_factory, Guid.NewGuid(), "Student");

        var response = await _client.PostAsJsonAsync(route, ForgedTutorBody);

        response.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
        (await CountTutorsAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Given_TutorToken_When_PostingTutorWithAnotherEmail_Then_NoProfileIsCreated()
    {
        _client.AuthenticateAs(_factory, Guid.NewGuid(), "Tutor", "real.tutor@tutormatch.ro");

        var response = await _client.PostAsJsonAsync("/api/tutors", ForgedTutorBody);

        response.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
        (await CountTutorsAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Given_NoToken_When_PostingTutor_Then_NoProfileIsCreated()
    {
        var response = await _client.PostAsJsonAsync("/api/tutors", ForgedTutorBody);

        response.IsSuccessStatusCode.Should().BeFalse();
        (await CountTutorsAsync()).Should().Be(0);
    }

    [Fact]
    public async Task Given_TutorRegistration_When_Registering_Then_ProfileIsBoundToTheAccount()
    {
        var request = new RegisterRequest("ion.tutor@tutormatch.ro", "StrongPassword123!", "Ion Popescu", "Tutor");

        var response = await _client.PostAsJsonAsync("/api/auth/register", request);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var auth = await response.Content.ReadFromJsonAsync<AuthResponse>();

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();
        var tutors = await db.Tutors.ToListAsync();

        tutors.Should().ContainSingle();
        tutors[0].Id.Should().Be(auth!.UserId);
        tutors[0].Email.Should().Be("ion.tutor@tutormatch.ro");
    }

    private async Task<int> CountTutorsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();
        return await db.Tutors.CountAsync();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _connection.Dispose();
    }
}
