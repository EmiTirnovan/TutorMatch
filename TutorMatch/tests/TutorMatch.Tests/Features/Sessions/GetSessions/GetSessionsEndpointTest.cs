using System.Collections.Concurrent;
using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Api.Features.Sessions.GetSessions;
using TutorMatch.Api.Infrastructure.Persistence;
using TutorMatch.Tests.Common;

namespace TutorMatch.Tests.Features.Sessions.GetSessions;

public class GetSessionsEndpointTests : IDisposable
{
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;
    private readonly string _connectionString = $"Data Source=get-sessions-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
    private readonly DbConnection _connection;
    private readonly SqlCaptureInterceptor _sqlCapture = new();

    private sealed class SqlCaptureInterceptor : DbCommandInterceptor
    {
        public ConcurrentQueue<string> ExecutedQueries { get; } = new();

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result)
        {
            ExecutedQueries.Enqueue(command.CommandText);
            return base.ReaderExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            ExecutedQueries.Enqueue(command.CommandText);
            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public void Clear()
        {
            while (ExecutedQueries.TryDequeue(out _)) { }
        }
    }

    public GetSessionsEndpointTests()
    {
        // 1. Open a keep-alive connection to keep the named shared-cache in-memory DB alive
        _connection = new SqliteConnection(_connectionString);
        _connection.Open();

        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                // 2. Remove the existing DbContext registration
                var descriptor = services.SingleOrDefault(d => d.ServiceType == typeof(DbContextOptions<TutorMatchDbContext>));
                if (descriptor != null) services.Remove(descriptor);

                // 3. Add DbContext using the shared-cache connection string and SQL capture interceptor
                services.AddDbContext<TutorMatchDbContext>(options =>
                {
                    options.UseSqlite(_connectionString);
                    options.AddInterceptors(_sqlCapture);
                });
            });
        });

        // 4. Ensure schema is created
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();
        db.Database.EnsureCreated();

        _client = _factory.CreateClient();
    }

    [Fact]
    public async Task Given_SessionsExistInDatabase_When_GettingSessions_Then_ReturnsOkWithSessionsList()
    {
        // Arrange
        var tutorId = Guid.NewGuid();
        var studentId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();
        var startTime = DateTime.UtcNow.AddDays(2);
        var endTime = startTime.AddHours(1);
        
        // Seed the database with Foreign Key dependencies and the Session itself using Raw SQL
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();
            
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO Tutors (Id, Name, Email, Bio, HourlyRate) VALUES ({0}, {1}, {2}, {3}, {4})", 
                tutorId, "Valy Tutor", "valy_getsessions@tutor.com", "Bio", 100);
                
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO Students (Id, Name, Email) VALUES ({0}, {1}, {2})", 
                studentId, "Student Y", "student_y@test.com");
                
            // Inserăm sesiunea (Status numeric presupus 0 în DB)
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO Sessions (Id, TutorId, StudentId, StartTime, EndTime, Status, Version) VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6})", 
                sessionId, tutorId, studentId, startTime, endTime, 0, 1);
        }

        // Act
        _client.AuthenticateAs(_factory, studentId, "Student");
        var response = await _client.GetAsync("/api/sessions");

        // Assert - HTTP
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        // Assert - Body
        var result = await response.Content.ReadFromJsonAsync<List<GetSessionsResponse>>();
        result.Should().NotBeNull();
        
        // Verificăm doar dacă lista conține sesiunea noastră, ignorând potențiale date de seeding global
        result.Should().Contain(s => s.Id == sessionId && s.TutorId == tutorId && s.StudentId == studentId);

        // Assert - Database
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();
            var exists = await db.Sessions.AnyAsync(s => s.Id == sessionId);
            
            exists.Should().BeTrue();
        }
    }

    [Fact]
    public async Task Given_DefaultDatabaseState_When_GettingSessions_Then_ReturnsOkAndNotNullList()
    {
        // Arrange
        // Fără inserări manuale.

        // Act
        _client.AuthenticateAs(_factory, Guid.NewGuid(), "Student");
        var response = await _client.GetAsync("/api/sessions");

        // Assert - HTTP
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        
        // Assert - Body
        var result = await response.Content.ReadFromJsonAsync<List<GetSessionsResponse>>();
        result.Should().NotBeNull(); // Nu folosim BeEmpty() conform regulii de Seed Independence.

        // Assert - Database
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();
            var canQuery = await db.Sessions.AnyAsync(); // Ne asigurăm doar că interogarea DB funcționează fără excepții.
        }
    }

    [Fact]
    public async Task Given_SessionsForMultipleUsers_When_GettingSessions_Then_FiltersInSqlAndReturnsOnlyAuthenticatedUsersSessions()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var otherTutorId = Guid.NewGuid();
        var otherStudentId = Guid.NewGuid();
        var asStudentSessionId = Guid.NewGuid();
        var asTutorSessionId = Guid.NewGuid();
        var unrelatedSessionId = Guid.NewGuid();
        var startTime = DateTime.UtcNow.AddDays(3);
        var endTime = startTime.AddHours(1);

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();

            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO Tutors (Id, Name, Email, Bio, HourlyRate) VALUES ({0}, {1}, {2}, {3}, {4})",
                userId, "Dual Role Tutor", "dual_tutor@test.com", "Bio", 90);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO Tutors (Id, Name, Email, Bio, HourlyRate) VALUES ({0}, {1}, {2}, {3}, {4})",
                otherTutorId, "Other Tutor", "other_tutor@test.com", "Bio", 100);

            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO Students (Id, Name, Email) VALUES ({0}, {1}, {2})",
                userId, "Dual Role Student", "dual_student@test.com");
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO Students (Id, Name, Email) VALUES ({0}, {1}, {2})",
                otherStudentId, "Other Student", "other_student@test.com");

            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO Sessions (Id, TutorId, StudentId, StartTime, EndTime, Status, Version) VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6})",
                asStudentSessionId, otherTutorId, userId, startTime, endTime, "Booked", 1);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO Sessions (Id, TutorId, StudentId, StartTime, EndTime, Status, Version) VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6})",
                asTutorSessionId, userId, otherStudentId, startTime.AddHours(2), endTime.AddHours(2), "Booked", 1);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO Sessions (Id, TutorId, StudentId, StartTime, EndTime, Status, Version) VALUES ({0}, {1}, {2}, {3}, {4}, {5}, {6})",
                unrelatedSessionId, otherTutorId, otherStudentId, startTime.AddHours(4), endTime.AddHours(4), "Booked", 1);
        }

        _sqlCapture.Clear();

        // Act
        _client.AuthenticateAs(_factory, userId, "Student");
        var response = await _client.GetAsync("/api/v2/sessions");

        // Assert - HTTP & Body
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<List<GetSessionsResponse>>();
        result.Should().NotBeNull();
        result!.Select(s => s.Id).Should().BeEquivalentTo(new[] { asStudentSessionId, asTutorSessionId });
        result.Should().NotContain(s => s.Id == unrelatedSessionId);

        // Assert - SQL filtering executed at DB level
        var sessionQueries = _sqlCapture.ExecutedQueries
            .Where(sql => sql.Contains("\"Sessions\"", StringComparison.OrdinalIgnoreCase))
            .ToList();
        sessionQueries.Should().ContainSingle();
        sessionQueries[0].Should().Contain("WHERE");
        sessionQueries[0].Should().Contain("StudentId");
        sessionQueries[0].Should().Contain("TutorId");
    }

    [Fact]
    public async Task Given_UnauthenticatedRequest_When_GettingSessions_Then_ReturnsUnauthorized()
    {
        _client.ClearAuth();

        var response = await _client.GetAsync("/api/sessions");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        _connection.Dispose();
    }
}