using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Domain.Tutors;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Discovery.SearchTutors;
using TutorMatch.Api.Infrastructure.Persistence;
using Xunit;

namespace TutorMatch.Tests.Features.Discovery.SearchTutors;

public class SearchTutorsSuspensionTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly TutorMatchDbContext _context;
    private readonly SearchTutorsQueryHandler _handler;

    public SearchTutorsSuspensionTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<TutorMatchDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new TutorMatchDbContext(options);
        _context.Database.EnsureCreated();
        _handler = new SearchTutorsQueryHandler(_context);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private async Task<Tutor> SeedTutorWithUserAsync(string name, bool suspended)
    {
        var userId = Guid.NewGuid();
        var email = $"{userId:N}@tutormatch.test";
        var user = new User(userId, email, "hash", name, "Tutor");
        if (suspended)
        {
            user.Suspend("Policy violation", DateTime.UtcNow);
        }

        var tutor = new Tutor(name, email, "Bio", 80m, userId);
        _context.Users.Add(user);
        _context.Tutors.Add(tutor);
        await _context.SaveChangesAsync();
        return tutor;
    }

    [Fact]
    public async Task Given_SuspendedAndActiveTutors_When_Searching_Then_SuspendedTutorIsExcludedFromResultsAndTotal()
    {
        var active = await SeedTutorWithUserAsync("Active Tutor", suspended: false);
        await SeedTutorWithUserAsync("Suspended Tutor", suspended: true);

        var result = await _handler.HandleAsync(new SearchTutorsQuery());

        result.IsSuccess.Should().BeTrue();
        result.Value.Tutors.Should().ContainSingle().Which.Id.Should().Be(active.Id);
        result.Value.TotalCount.Should().Be(1);
    }

    [Fact]
    public async Task Given_TutorWithoutUserRecord_When_Searching_Then_TutorRemainsVisible()
    {
        var legacyTutor = new Tutor("Demo Tutor", "demo@tutormatch.test", "Bio", 60m);
        _context.Tutors.Add(legacyTutor);
        await _context.SaveChangesAsync();

        var result = await _handler.HandleAsync(new SearchTutorsQuery());

        result.Value.Tutors.Should().ContainSingle().Which.Id.Should().Be(legacyTutor.Id);
    }

    [Fact]
    public async Task Given_TutorSuspendedThenUnsuspended_When_Searching_Then_TutorIsVisibleAgain()
    {
        var tutor = await SeedTutorWithUserAsync("Returning Tutor", suspended: true);
        var user = await _context.Users.SingleAsync(u => u.Id == tutor.Id);
        user.Unsuspend();
        await _context.SaveChangesAsync();

        var result = await _handler.HandleAsync(new SearchTutorsQuery());

        result.Value.Tutors.Should().ContainSingle().Which.Id.Should().Be(tutor.Id);
    }
}
