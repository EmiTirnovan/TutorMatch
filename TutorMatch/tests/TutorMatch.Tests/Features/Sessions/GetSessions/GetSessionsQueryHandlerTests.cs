using FluentAssertions;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Common;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Features.Sessions.GetSessions;
using Xunit;

namespace TutorMatch.Tests.Features.Sessions.GetSessions;

public class GetSessionsQueryHandlerTests
{
    private sealed class FakeSessionRepository : ISessionRepository
    {
        private readonly List<Session> _sessions = new();

        public int GetAllCallCount { get; private set; }
        public List<Guid> GetByUserIdCalls { get; } = new();

        public void Add(Session session)
        {
            _sessions.Add(session);
        }

        public Session? GetById(Guid id)
        {
            return _sessions.FirstOrDefault(s => s.Id == id);
        }

        public IReadOnlyList<Session> GetAll()
        {
            GetAllCallCount++;
            return _sessions.AsReadOnly();
        }

        public IReadOnlyList<Session> GetByUserId(Guid userId)
        {
            GetByUserIdCalls.Add(userId);
            return _sessions
                .Where(s => s.StudentId == userId || s.TutorId == userId)
                .ToList()
                .AsReadOnly();
        }

        public void Update(Session session)
        {
            var index = _sessions.FindIndex(s => s.Id == session.Id);
            if (index >= 0)
            {
                _sessions[index] = session;
            }
        }

        public bool Delete(Guid id)
        {
            var session = _sessions.FirstOrDefault(s => s.Id == id);
            if (session is null)
            {
                return false;
            }

            _sessions.Remove(session);
            return true;
        }
    }

    [Fact]
    public async Task Given_sessionsExistForUserAsStudentAndTutor_When_handlingGetSessions_Then_callsGetByUserIdAndReturnsOnlyMatchingMappedResponses()
    {
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var anotherUserId = Guid.NewGuid();

        var asStudent = Session.Create(otherUserId, userId, new DateRange(new DateTime(2026, 10, 24, 10, 0, 0), new DateTime(2026, 10, 24, 11, 0, 0)));
        var asTutor = Session.Create(userId, anotherUserId, new DateRange(new DateTime(2026, 10, 25, 9, 0, 0), new DateTime(2026, 10, 25, 10, 0, 0)));
        var unrelated = Session.Create(otherUserId, anotherUserId, new DateRange(new DateTime(2026, 10, 26, 9, 0, 0), new DateTime(2026, 10, 26, 10, 0, 0)));

        var repository = new FakeSessionRepository();
        repository.Add(asStudent);
        repository.Add(asTutor);
        repository.Add(unrelated);
        var handler = new GetSessionsQueryHandler(repository);

        var result = await handler.HandleAsync(new GetSessionsQuery(userId));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(2);
        result.Value.Select(s => s.Id).Should().BeEquivalentTo(new[] { asStudent.Id, asTutor.Id });
        repository.GetByUserIdCalls.Should().ContainSingle().Which.Should().Be(userId);
        repository.GetAllCallCount.Should().Be(0);
    }

    [Fact]
    public async Task Given_emptyUserId_When_handlingGetSessions_Then_returnsEmptyListWithoutQueryingRepository()
    {
        var repository = new FakeSessionRepository();
        repository.Add(Session.Create(Guid.NewGuid(), Guid.NewGuid(), new DateRange(new DateTime(2026, 10, 24, 10, 0, 0), new DateTime(2026, 10, 24, 11, 0, 0))));
        var handler = new GetSessionsQueryHandler(repository);

        var result = await handler.HandleAsync(new GetSessionsQuery(Guid.Empty));

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().BeEmpty();
        repository.GetAllCallCount.Should().Be(0);
        repository.GetByUserIdCalls.Should().BeEmpty();
    }
}
