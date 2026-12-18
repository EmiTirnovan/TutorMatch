using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Api.Domain.Common;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Domain.Students;
using TutorMatch.Api.Domain.Tutors;
using TutorMatch.Api.Features.Analytics.GetStudentAnalytics;
using TutorMatch.Api.Features.Analytics.GetTutorAnalytics;
using TutorMatch.Api.Infrastructure.Persistence;
using TutorMatch.Tests.Common;
using Xunit;

namespace TutorMatch.Tests.Features.Analytics;

public class AnalyticsEndpointTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly SqliteConnection _connection;
    private readonly HttpClient _client;
    private readonly Tutor _tutor = new("Endpoint Tutor", "endpoint-tutor@test.com", "Bio", 60m);
    private readonly Student _student = new(Guid.NewGuid(), "Endpoint Student", "endpoint-student@test.com");

    public AnalyticsEndpointTests()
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
        db.Tutors.Add(_tutor);
        db.Students.Add(_student);
        var start = DateTime.UtcNow.AddDays(-3);
        db.Sessions.Add(new Session(
            Guid.NewGuid(), _tutor.Id, _student.Id, new DateRange(start, start.AddHours(2)), SessionStatus.Completed, subject: "Math"));
        db.SaveChanges();

        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task Given_Student_When_GettingStudentAnalytics_Then_ReturnsOwnMetrics()
    {
        _client.AuthenticateAs(_factory, _student.Id, "Student");

        var response = await _client.GetAsync("/api/analytics/student?period=30d");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<StudentAnalyticsResponse>();
        body!.Kpis.CompletedSessions.Should().Be(1);
        body.Kpis.TotalHoursLearned.Should().Be(2);
        body.Kpis.EstimatedTotalSpent.Should().Be(120m);
        body.TopTutors.Should().ContainSingle(t => t.TutorName == "Endpoint Tutor");
    }

    [Fact]
    public async Task Given_Tutor_When_GettingTutorAnalytics_Then_ReturnsOwnMetrics()
    {
        _client.AuthenticateAs(_factory, _tutor.Id, "Tutor");

        var response = await _client.GetAsync("/api/v1/analytics/tutor?period=all");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadFromJsonAsync<TutorAnalyticsResponse>();
        body!.Kpis.CompletedSessions.Should().Be(1);
        body.Kpis.EstimatedEarnings.Should().Be(120m);
        body.Kpis.CompletionRatePercent.Should().Be(100);
        body.TopStudents.Should().ContainSingle(s => s.StudentName == "Endpoint Student");
    }

    [Fact]
    public async Task Given_Student_When_GettingTutorAnalytics_Then_ReturnsForbidden()
    {
        _client.AuthenticateAs(_factory, _student.Id, "Student");

        var response = await _client.GetAsync("/api/analytics/tutor");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Given_Tutor_When_GettingStudentAnalytics_Then_ReturnsForbidden()
    {
        _client.AuthenticateAs(_factory, _tutor.Id, "Tutor");

        var response = await _client.GetAsync("/api/analytics/student");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Given_AnonymousCaller_When_GettingAnalytics_Then_ReturnsUnauthorized()
    {
        var response = await _client.GetAsync("/api/analytics/student");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Given_InvalidPeriod_When_GettingAnalytics_Then_ReturnsBadRequest()
    {
        _client.AuthenticateAs(_factory, _student.Id, "Student");

        var response = await _client.GetAsync("/api/analytics/student?period=7d");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _connection.Dispose();
    }
}
