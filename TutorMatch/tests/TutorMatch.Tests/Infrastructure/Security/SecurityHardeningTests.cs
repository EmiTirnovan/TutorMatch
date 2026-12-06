using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using TutorMatch.Api.Domain.Students;
using TutorMatch.Api.Domain.Tutors;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Auth.Google;
using TutorMatch.Api.Features.Auth.Register;
using TutorMatch.Api.Infrastructure.Persistence;
using TutorMatch.Api.Infrastructure.Security;
using TutorMatch.Tests.Common.Fakes;
using Xunit;

namespace TutorMatch.Tests.Infrastructure.Security;

public class SecurityHardeningTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public SecurityHardeningTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<TutorMatchDbContext>));
                if (descriptor != null) services.Remove(descriptor);

                services.AddDbContext<TutorMatchDbContext>(options =>
                {
                    options.UseSqlite(_connection);
                });
            });
        });

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();
        db.Database.EnsureCreated();

        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _connection.Dispose();
    }

    private string GenerateTokenFor(Guid userId, string email, string role = "Student")
    {
        using var scope = _factory.Services.CreateScope();
        var generator = scope.ServiceProvider.GetRequiredService<IJwtTokenGenerator>();
        var user = new User(userId, email, "hash", "Test User", role);
        return generator.GenerateToken(user);
    }

    [Fact]
    public async Task Given_ArbitraryRole_When_Registering_Then_ReturnsValidationFailure()
    {
        var userRepo = new FakeUserRepository();
        var studentRepo = new FakeStudentRepository();
        var hasher = new BCryptPasswordHasher();
        var jwt = new JwtTokenGenerator(Options.Create(new JwtOptions()));
        var handler = new RegisterCommandHandler(userRepo, studentRepo, hasher, jwt);

        var result = await handler.HandleAsync(new RegisterCommand("evil@test.com", "Password123!", "Evil User", "Admin"));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("Auth.InvalidRole");
    }

    [Fact]
    public async Task Given_UnverifiedGoogleEmail_When_Authenticating_Then_ReturnsValidationFailure()
    {
        var userRepo = new FakeUserRepository();
        var studentRepo = new FakeStudentRepository();
        var fakeGoogle = new FakeGoogleAuthService
        {
            Validator = _ => new GoogleUserInfo("g-1", "victim@test.com", "Victim", EmailVerified: false)
        };
        var jwt = new JwtTokenGenerator(Options.Create(new JwtOptions()));
        var handler = new GoogleAuthCommandHandler(userRepo, studentRepo, fakeGoogle, jwt);

        var result = await handler.HandleAsync(new GoogleAuthCommand("unverified-token", "Student"));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("Auth.UnverifiedEmail");
    }

    [Fact]
    public async Task Given_UserAWithJwt_When_UpdatingTutorBProfile_Then_ReturnsForbidden()
    {
        var userAId = Guid.NewGuid();
        var tutorBId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var tutorRepo = scope.ServiceProvider.GetRequiredService<ITutorRepository>();
            tutorRepo.Add(new Tutor("Tutor B", "tutorb@test.com", "Bio for tutor B", 80m, tutorBId));
        }

        var token = GenerateTokenFor(userAId, "usera@test.com", "Tutor");
        using var request = new HttpRequestMessage(HttpMethod.Put, $"/api/v2/tutors/{tutorBId}/profile")
        {
            Content = JsonContent.Create(new { Name = "Hacked", Bio = "Hacked bio text", HourlyRate = 1m })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Given_UserAWithJwt_When_ReadingOrUpdatingStudentB_Then_ReturnsForbidden()
    {
        var userAId = Guid.NewGuid();
        var studentBId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var studentRepo = scope.ServiceProvider.GetRequiredService<IStudentRepository>();
            studentRepo.Add(new Student(studentBId, "Student B", "studentb@test.com"));
        }

        var token = GenerateTokenFor(userAId, "usera@test.com", "Student");

        using var getReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v2/students/{studentBId}");
        getReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var getResp = await _client.SendAsync(getReq);
        getResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var putReq = new HttpRequestMessage(HttpMethod.Put, $"/api/v2/students/{studentBId}")
        {
            Content = JsonContent.Create(new { Name = "Hacked Student" })
        };
        putReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var putResp = await _client.SendAsync(putReq);
        putResp.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Given_AnyApiResponse_When_Requested_Then_IncludesSecurityHeaders()
    {
        var response = await _client.GetAsync("/");

        response.Headers.TryGetValues("X-Content-Type-Options", out var nosniff).Should().BeTrue();
        nosniff.Should().Contain("nosniff");
        response.Headers.TryGetValues("X-Frame-Options", out var frameOptions).Should().BeTrue();
        frameOptions.Should().Contain("DENY");
        response.Headers.TryGetValues("Referrer-Policy", out var referrer).Should().BeTrue();
        referrer.Should().Contain("strict-origin-when-cross-origin");
    }

    [Fact]
    public async Task Given_StudentRoleJwt_When_CallingTutorOnlyEndpoint_Then_ReturnsForbidden()
    {
        var studentId = Guid.NewGuid();
        var token = GenerateTokenFor(studentId, "student@test.com", "Student");

        using var req = new HttpRequestMessage(HttpMethod.Put, $"/api/v2/tutors/{studentId}/availability")
        {
            Content = JsonContent.Create(new { Availability = Array.Empty<object>() })
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(req);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Given_TutorRoleJwt_When_CallingStudentOnlyBookingEndpoint_Then_ReturnsForbidden()
    {
        var tutorId = Guid.NewGuid();
        var token = GenerateTokenFor(tutorId, "tutor@test.com", "Tutor");

        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v2/sessions")
        {
            Content = JsonContent.Create(new
            {
                TutorId = Guid.NewGuid(),
                StartTime = DateTime.UtcNow.AddDays(1),
                EndTime = DateTime.UtcNow.AddDays(1).AddHours(1)
            })
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(req);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public void Given_DisallowedHtmlOrScriptInput_When_CreatingDomainEntities_Then_ThrowsArgumentException()
    {
        var xssPayload = "<script>alert('xss')</script>";

        Action createUser = () => new User(Guid.NewGuid(), "a@b.com", "hash", xssPayload, "Student");
        Action createStudent = () => new Student(Guid.NewGuid(), xssPayload, "a@b.com");
        Action createTutor = () => new Tutor("Valid Name", "t@b.com", xssPayload, 50m);
        Action createRating = () => new Rating(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 5, "<img src=x onerror=alert(1)>");

        createUser.Should().Throw<ArgumentException>();
        createStudent.Should().Throw<ArgumentException>();
        createTutor.Should().Throw<ArgumentException>();
        createRating.Should().Throw<ArgumentException>();
    }
}
