using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Domain.Common;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Domain.Students;
using TutorMatch.Api.Domain.Tutors;
using TutorMatch.Api.Infrastructure.Persistence;

namespace TutorMatch.Tests.Features.Analytics;

/// <summary>
/// Shared SQLite in-memory dataset for analytics tests. "Now" is Monday 2026-06-15 12:00 UTC.
///
/// Student Ana with tutor Alpha (100/h) and tutor Beta (50/h):
///   s1 Alpha Completed  now-5d  2h   Math     Online   rated 5
///   s2 Alpha Completed  now-10d 1h   Math     Physical
///   s3 Beta  Completed  now-20d 1.5h Physics  Online   rated 3
///   s4 Beta  Cancelled  now-3d  1h
///   s5 Alpha LateCanc.  now-2d  1h
///   s6 Alpha Booked     now+2d  1h   (upcoming)
///   s7 Alpha Completed  now-60d 1h   Math              rated 4  (outside 30d)
/// Student Bob with tutor Alpha:
///   s8 Alpha Completed  now-1d  1h   Chemistry         rated 2
/// </summary>
public sealed class AnalyticsTestData : IDisposable
{
    public static readonly DateTime Now = new(2026, 6, 15, 12, 0, 0, DateTimeKind.Utc);

    private readonly SqliteConnection _connection;

    public TutorMatchDbContext Context { get; }
    public Tutor Alpha { get; } = new("Alpha Tutor", "alpha@test.com", "Bio", 100m);
    public Tutor Beta { get; } = new("Beta Tutor", "beta@test.com", "Bio", 50m);
    public Tutor Idle { get; } = new("Idle Tutor", "idle@test.com", "Bio", 80m);
    public Student Ana { get; } = new(Guid.NewGuid(), "Ana Student", "ana@test.com");
    public Student Bob { get; } = new(Guid.NewGuid(), "Bob Student", "bob@test.com");
    public Student Newbie { get; } = new(Guid.NewGuid(), "New Student", "new@test.com");

    public AnalyticsTestData()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<TutorMatchDbContext>()
            .UseSqlite(_connection)
            .Options;

        Context = new TutorMatchDbContext(options);
        Context.Database.EnsureCreated();
        Seed();
    }

    private void Seed()
    {
        Context.Tutors.AddRange(Alpha, Beta, Idle);
        Context.Students.AddRange(Ana, Bob, Newbie);

        var s1 = Add(Alpha, Ana, SessionStatus.Completed, -5 * 24, 2, "Math");
        Add(Alpha, Ana, SessionStatus.Completed, -10 * 24, 1, "Math", SessionType.Physical);
        var s3 = Add(Beta, Ana, SessionStatus.Completed, -20 * 24, 1.5, "Physics");
        Add(Beta, Ana, SessionStatus.Cancelled, -3 * 24, 1);
        Add(Alpha, Ana, SessionStatus.LateCancelled, -2 * 24, 1);
        Add(Alpha, Ana, SessionStatus.Booked, 2 * 24, 1);
        var s7 = Add(Alpha, Ana, SessionStatus.Completed, -60 * 24, 1, "Math");
        var s8 = Add(Alpha, Bob, SessionStatus.Completed, -1 * 24, 1, "Chemistry");

        Context.Ratings.AddRange(
            new Rating(s1.Id, Alpha.Id, Ana.Id, 5),
            new Rating(s3.Id, Beta.Id, Ana.Id, 3),
            new Rating(s7.Id, Alpha.Id, Ana.Id, 4),
            new Rating(s8.Id, Alpha.Id, Bob.Id, 2));

        Context.SaveChanges();
        Context.ChangeTracker.Clear();
    }

    private Session Add(
        Tutor tutor,
        Student student,
        SessionStatus status,
        double startOffsetHours,
        double durationHours,
        string? subject = null,
        SessionType type = SessionType.Online)
    {
        var start = Now.AddHours(startOffsetHours);
        var session = new Session(
            Guid.NewGuid(),
            tutor.Id,
            student.Id,
            new DateRange(start, start.AddHours(durationHours)),
            status,
            subject: subject,
            type: type,
            locationName: type == SessionType.Physical ? "Biblioteca Centrala" : null);

        Context.Sessions.Add(session);
        return session;
    }

    public void Dispose()
    {
        Context.Dispose();
        _connection.Dispose();
    }
}
