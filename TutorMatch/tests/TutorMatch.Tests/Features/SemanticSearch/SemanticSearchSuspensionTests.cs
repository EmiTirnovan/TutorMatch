using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Domain.Tutors;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Discovery.SearchTutors;
using TutorMatch.Api.Features.SemanticSearch;
using TutorMatch.Api.Features.SemanticSearch.Services;
using TutorMatch.Api.Infrastructure.Persistence;
using TutorMatch.Tests.Features.SemanticSearch.Fakes;
using Xunit;

namespace TutorMatch.Tests.Features.SemanticSearch;

public class SemanticSearchSuspensionTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly TutorMatchDbContext _context;
    private readonly FakeOllamaClient _fakeOllama = new();
    private readonly SemanticSearchQueryHandler _handler;

    public SemanticSearchSuspensionTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<TutorMatchDbContext>()
            .UseSqlite(_connection)
            .Options;

        _context = new TutorMatchDbContext(options);
        _context.Database.EnsureCreated();
        _handler = new SemanticSearchQueryHandler(_fakeOllama, _context, new SearchTutorsQueryHandler(_context));
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    private async Task<Tutor> SeedTutorAsync(string name, bool suspended, float[] embedding)
    {
        var userId = Guid.NewGuid();
        var email = $"{userId:N}@tutormatch.test";
        var user = new User(userId, email, "hash", name, "Tutor");
        if (suspended)
        {
            user.Suspend("Policy violation", DateTime.UtcNow);
        }

        var tutor = new Tutor(name, email, "Bio about mathematics", 80m, userId);
        _context.Users.Add(user);
        _context.Tutors.Add(tutor);
        _context.TutorEmbeddings.Add(new TutorEmbedding(tutor.Id, VectorMath.Serialize(embedding)));
        await _context.SaveChangesAsync();
        return tutor;
    }

    [Fact]
    public async Task Given_SuspendedTutorWithBestEmbeddingMatch_When_SearchingSemantically_Then_TutorIsExcluded()
    {
        _fakeOllama.EmbeddingGenerator = _ => [1.0f, 0.0f];
        await SeedTutorAsync("Suspended Best Match", suspended: true, [1.0f, 0.0f]);
        var active = await SeedTutorAsync("Active Weaker Match", suspended: false, [0.7071f, 0.7071f]);

        var result = await _handler.HandleAsync(new SemanticSearchQuery("mathematics"));

        result.IsSuccess.Should().BeTrue();
        result.Value.Mode.Should().Be(SemanticSearchQueryHandler.ModeSemantic);
        result.Value.Results.Should().ContainSingle().Which.TutorId.Should().Be(active.Id);
    }

    [Fact]
    public async Task Given_OnlySuspendedTutors_When_SearchingSemantically_Then_ReturnsNoResults()
    {
        _fakeOllama.EmbeddingGenerator = _ => [1.0f, 0.0f];
        await SeedTutorAsync("Suspended", suspended: true, [1.0f, 0.0f]);

        var result = await _handler.HandleAsync(new SemanticSearchQuery("mathematics"));

        result.Value.Results.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_OllamaDown_When_SearchingWithSuspendedTutor_Then_KeywordFallbackAlsoExcludesSuspendedTutor()
    {
        _fakeOllama.ExceptionToThrow = new TimeoutException("Ollama unavailable");
        var subject = new Subject("Mathematics");
        _context.Subjects.Add(subject);

        var suspendedId = Guid.NewGuid();
        var suspendedUser = new User(suspendedId, "s@tutormatch.test", "hash", "Suspended", "Tutor");
        suspendedUser.Suspend("Policy violation", DateTime.UtcNow);
        var suspendedTutor = new Tutor("Suspended", "s@tutormatch.test", "Bio", 80m, suspendedId);
        suspendedTutor.AddSubject(subject);
        _context.Users.Add(suspendedUser);
        _context.Tutors.Add(suspendedTutor);
        await _context.SaveChangesAsync();

        var result = await _handler.HandleAsync(new SemanticSearchQuery("Mathematics"));

        result.Value.Mode.Should().Be(SemanticSearchQueryHandler.ModeKeyword);
        result.Value.Results.Should().BeEmpty();
    }
}
