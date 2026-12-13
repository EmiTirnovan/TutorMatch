using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Common;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Domain.Students;
using TutorMatch.Api.Domain.Tutors;
using TutorMatch.Api.Features.Sessions.BookSession;
using TutorMatch.Tests.Common.Fakes;
using Xunit;

namespace TutorMatch.Tests.Features.Sessions.BookSession;

public class BookSessionCommandHandlerTests
{
    private static readonly Guid StaticTutorId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid StaticStudentId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    private static readonly Guid StaticOtherStudentId = Guid.Parse("33333333-3333-3333-3333-333333333333");
    private static readonly Guid StaticNonExistentTutorId = Guid.Parse("44444444-4444-4444-4444-444444444444");
    private static readonly Guid StaticNonExistentStudentId = Guid.Parse("55555555-5555-5555-5555-555555555555");
    private static readonly Guid StaticPastSession1Id = Guid.Parse("66666666-6666-6666-6666-666666666666");
    private static readonly Guid StaticPastSession2Id = Guid.Parse("77777777-7777-7777-7777-777777777777");

    private sealed class FakeSessionRepository : ISessionRepository
    {
        public Action<Session>? AddBehavior { get; set; }
        private readonly Dictionary<Guid, Session> _sessions = new();

        public void Add(Session session)
        {
            AddBehavior?.Invoke(session);
            _sessions[session.Id] = session;
        }

        public Session? GetById(Guid id) =>
            _sessions.TryGetValue(id, out var session) ? session : null;

        public IReadOnlyList<Session> GetAll() =>
            _sessions.Values.ToList().AsReadOnly();

        public IReadOnlyList<Session> GetByUserId(Guid userId) =>
            _sessions.Values.Where(s => s.StudentId == userId || s.TutorId == userId).ToList().AsReadOnly();

        public void Update(Session session) =>
            _sessions[session.Id] = session;

        public bool Delete(Guid id) =>
            _sessions.Remove(id);
    }

    private sealed class FakeTutorRepository : ITutorRepository
    {
        private readonly Dictionary<Guid, Tutor> _tutors = new();

        public void Add(Tutor tutor) =>
            _tutors[tutor.Id] = tutor;

        public Tutor? GetById(Guid id) =>
            _tutors.TryGetValue(id, out var tutor) ? tutor : null;

        public IReadOnlyList<Tutor> GetAll() =>
            _tutors.Values.ToList().AsReadOnly();

        public void Update(Tutor tutor) =>
            _tutors[tutor.Id] = tutor;

        public bool Delete(Guid id) =>
            _tutors.Remove(id);

        public Subject GetOrCreateSubject(string name) => new Subject(name);
    }

    private sealed class FakeStudentRepository : IStudentRepository
    {
        private readonly Dictionary<Guid, Student> _students = new();

        public void Add(Student student) =>
            _students[student.Id] = student;

        public Student? GetById(Guid id) =>
            _students.TryGetValue(id, out var student) ? student : null;

        public IReadOnlyList<Student> GetAll() =>
            _students.Values.ToList().AsReadOnly();

        public void Update(Student student) =>
            _students[student.Id] = student;

        public bool Delete(Guid id) =>
            _students.Remove(id);
    }

    [Fact]
    public async Task Given_validCommand_When_handlingBookSession_Then_returnsSuccessfulResult()
    {
        var sessionRepo = new FakeSessionRepository();
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, new FakeMeetingService());
        var tutorId = StaticTutorId;
        var studentId = StaticStudentId;
        var start = new DateTime(2026, 11, 2, 10, 0, 0);
        var end = new DateTime(2026, 11, 2, 11, 0, 0);
        var tutor = new Tutor("Tutor Name", "tutor@test.com", "Bio", 50, tutorId);
        tutor.AddAvailability(new DateRange(start, end));
        tutorRepo.Add(tutor);
        var student = new Student(studentId, "Student Name", "student@test.com");
        studentRepo.Add(student);
        var command = new BookSessionCommand(tutorId, studentId, start, end);

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeTrue();
        result.Value.TutorId.Should().Be(tutorId);
        result.Value.StudentId.Should().Be(studentId);
        result.Value.StartTime.Should().Be(start);
        result.Value.EndTime.Should().Be(end);
        result.Value.Status.Should().Be(SessionStatus.Booked);
        result.Value.Version.Should().Be(1);
    }

    [Fact]
    public async Task Given_validCommandWithSubjectAndNotes_When_handlingBookSession_Then_returnsSessionWithSubjectAndNotes()
    {
        var sessionRepo = new FakeSessionRepository();
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, new FakeMeetingService());
        var tutorId = StaticTutorId;
        var studentId = StaticStudentId;
        var start = new DateTime(2026, 11, 2, 10, 0, 0);
        var end = new DateTime(2026, 11, 2, 11, 0, 0);
        var tutor = new Tutor("Tutor Name", "tutor@test.com", "Bio", 50, tutorId);
        tutor.AddAvailability(new DateRange(start, end));
        tutorRepo.Add(tutor);
        var student = new Student(studentId, "Student Name", "student@test.com");
        studentRepo.Add(student);
        var command = new BookSessionCommand(tutorId, studentId, start, end, "Algoritmi Avansati", "Pregatire examen grafuri si arbori");

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeTrue();
        result.Value.Subject.Should().Be("Algoritmi Avansati");
        result.Value.Notes.Should().Be("Pregatire examen grafuri si arbori");

        var savedSession = sessionRepo.GetById(result.Value.Id);
        savedSession.Should().NotBeNull();
        savedSession!.Subject.Should().Be("Algoritmi Avansati");
        savedSession.Notes.Should().Be("Pregatire examen grafuri si arbori");
    }

    [Fact]
    public async Task Given_emptyTutorId_When_handlingBookSession_Then_returnsValidationError()
    {
        var sessionRepo = new FakeSessionRepository();
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, new FakeMeetingService());
        var command = new BookSessionCommand(Guid.Empty, StaticStudentId, new DateTime(2026, 11, 2, 10, 0, 0), new DateTime(2026, 11, 2, 11, 0, 0));

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Session.Validation");
    }

    [Fact]
    public async Task Given_emptyStudentId_When_handlingBookSession_Then_returnsValidationError()
    {
        var sessionRepo = new FakeSessionRepository();
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, new FakeMeetingService());
        var command = new BookSessionCommand(StaticTutorId, Guid.Empty, new DateTime(2026, 11, 2, 10, 0, 0), new DateTime(2026, 11, 2, 11, 0, 0));

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Session.Validation");
    }

    [Fact]
    public async Task Given_sameTutorAndStudentId_When_handlingBookSession_Then_returnsValidationError()
    {
        var sessionRepo = new FakeSessionRepository();
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, new FakeMeetingService());
        var id = StaticTutorId;
        var start = new DateTime(2026, 11, 2, 10, 0, 0);
        var end = new DateTime(2026, 11, 2, 11, 0, 0);
        var tutor = new Tutor("Tutor", "tutor@test.com", "Bio", 50, id);
        tutor.AddAvailability(new DateRange(start, end));
        tutorRepo.Add(tutor);
        var student = new Student(id, "Student", "student@test.com");
        studentRepo.Add(student);
        var command = new BookSessionCommand(id, id, start, end);

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Session.Validation");
    }

    [Fact]
    public async Task Given_invalidDateRange_When_handlingBookSession_Then_returnsValidationError()
    {
        var sessionRepo = new FakeSessionRepository();
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, new FakeMeetingService());
        var command = new BookSessionCommand(StaticTutorId, StaticStudentId, new DateTime(2026, 11, 2, 11, 0, 0), new DateTime(2026, 11, 2, 10, 0, 0));

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Session.Validation");
    }

    [Fact]
    public async Task Given_nonExistentTutor_When_handlingBookSession_Then_returnsNotFoundError()
    {
        var sessionRepo = new FakeSessionRepository();
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, new FakeMeetingService());
        var tutorId = StaticNonExistentTutorId;
        var studentId = StaticStudentId;
        var student = new Student(studentId, "Student", "student@test.com");
        studentRepo.Add(student);
        var command = new BookSessionCommand(tutorId, studentId, new DateTime(2026, 11, 2, 10, 0, 0), new DateTime(2026, 11, 2, 11, 0, 0));

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Tutor.NotFound");
    }

    [Fact]
    public async Task Given_nonExistentStudent_When_handlingBookSession_Then_returnsNotFoundError()
    {
        var sessionRepo = new FakeSessionRepository();
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, new FakeMeetingService());
        var tutorId = StaticTutorId;
        var studentId = StaticNonExistentStudentId;
        var tutor = new Tutor("Tutor", "tutor@test.com", "Bio", 50, tutorId);
        tutor.AddAvailability(new DateRange(new DateTime(2026, 11, 2, 10, 0, 0), new DateTime(2026, 11, 2, 12, 0, 0)));
        tutorRepo.Add(tutor);
        var command = new BookSessionCommand(tutorId, studentId, new DateTime(2026, 11, 2, 10, 0, 0), new DateTime(2026, 11, 2, 11, 0, 0));

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.NotFound);
        result.Error.Code.Should().Be("Student.NotFound");
    }

    [Fact]
    public async Task Given_intervalOutsideTutorAvailability_When_handlingBookSession_Then_returnsValidationError()
    {
        var sessionRepo = new FakeSessionRepository();
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, new FakeMeetingService());
        var tutorId = StaticTutorId;
        var studentId = StaticStudentId;
        var tutor = new Tutor("Tutor", "tutor@test.com", "Bio", 50, tutorId);
        tutor.AddAvailability(new DateRange(new DateTime(2026, 11, 2, 10, 0, 0), new DateTime(2026, 11, 2, 11, 0, 0)));
        tutorRepo.Add(tutor);
        var student = new Student(studentId, "Student", "student@test.com");
        studentRepo.Add(student);
        var command = new BookSessionCommand(tutorId, studentId, new DateTime(2026, 11, 2, 12, 0, 0), new DateTime(2026, 11, 2, 13, 0, 0));

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Session.Validation");
    }

    [Fact]
    public async Task Given_studentHavingTwoSessionsOnSameDay_When_handlingBookSession_Then_returnsValidationError()
    {
        var sessionRepo = new FakeSessionRepository();
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, new FakeMeetingService());
        var tutorId = StaticTutorId;
        var studentId = StaticStudentId;
        var tutor = new Tutor("Tutor", "tutor@test.com", "Bio", 50, tutorId);
        tutor.AddAvailability(new DateRange(new DateTime(2026, 11, 2, 8, 0, 0), new DateTime(2026, 11, 2, 18, 0, 0)));
        tutorRepo.Add(tutor);
        var student = new Student(studentId, "Student", "student@test.com");
        studentRepo.Add(student);
        var s1 = new Session(StaticPastSession1Id, StaticTutorId, studentId, new DateRange(new DateTime(2026, 11, 2, 9, 0, 0), new DateTime(2026, 11, 2, 10, 0, 0)));
        var s2 = new Session(StaticPastSession2Id, StaticTutorId, studentId, new DateRange(new DateTime(2026, 11, 2, 11, 0, 0), new DateTime(2026, 11, 2, 12, 0, 0)));
        sessionRepo.Add(s1);
        sessionRepo.Add(s2);
        var command = new BookSessionCommand(tutorId, studentId, new DateTime(2026, 11, 2, 14, 0, 0), new DateTime(2026, 11, 2, 15, 0, 0));

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Session.DailyLimit");
        result.Error.Description.Should().Contain("Student already has 2 booked sessions today");
    }

    [Fact]
    public async Task Given_studentHavingOverlappingSession_When_handlingBookSession_Then_returnsConflictError()
    {
        var sessionRepo = new FakeSessionRepository();
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, new FakeMeetingService());
        var tutorId = StaticTutorId;
        var studentId = StaticStudentId;
        var tutor = new Tutor("Tutor", "tutor@test.com", "Bio", 50, tutorId);
        tutor.AddAvailability(new DateRange(new DateTime(2026, 11, 2, 8, 0, 0), new DateTime(2026, 11, 2, 18, 0, 0)));
        tutorRepo.Add(tutor);
        var student = new Student(studentId, "Student", "student@test.com");
        studentRepo.Add(student);
        var existingSession = new Session(StaticPastSession1Id, StaticTutorId, studentId, new DateRange(new DateTime(2026, 11, 2, 10, 0, 0), new DateTime(2026, 11, 2, 11, 30, 0)));
        sessionRepo.Add(existingSession);
        var command = new BookSessionCommand(tutorId, studentId, new DateTime(2026, 11, 2, 11, 0, 0), new DateTime(2026, 11, 2, 12, 0, 0));

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("Session.Conflict");
    }

    [Fact]
    public async Task Given_tutorHavingOverlappingSession_When_handlingBookSession_Then_returnsConflictError()
    {
        var sessionRepo = new FakeSessionRepository();
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, new FakeMeetingService());
        var tutorId = StaticTutorId;
        var student1Id = StaticStudentId;
        var student2Id = StaticOtherStudentId;
        var tutor = new Tutor("Tutor", "tutor@test.com", "Bio", 50, tutorId);
        tutor.AddAvailability(new DateRange(new DateTime(2026, 11, 2, 8, 0, 0), new DateTime(2026, 11, 2, 18, 0, 0)));
        tutorRepo.Add(tutor);
        var student1 = new Student(student1Id, "Student 1", "student1@test.com");
        var student2 = new Student(student2Id, "Student 2", "student2@test.com");
        studentRepo.Add(student1);
        studentRepo.Add(student2);
        var existingSession = new Session(StaticPastSession1Id, tutorId, student1Id, new DateRange(new DateTime(2026, 11, 2, 10, 0, 0), new DateTime(2026, 11, 2, 11, 0, 0)));
        sessionRepo.Add(existingSession);
        var command = new BookSessionCommand(tutorId, student2Id, new DateTime(2026, 11, 2, 10, 30, 0), new DateTime(2026, 11, 2, 11, 30, 0));

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("Session.Conflict");
    }

    [Fact]
    public async Task Given_studentAlreadyHasSessionInAggregate_When_handlingBookSession_Then_doesNotAddDuplicateSessionToAggregate()
    {
        var sessionRepo = new FakeSessionRepository();
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, new FakeMeetingService());
        var tutorId = StaticTutorId;
        var studentId = StaticStudentId;
        var tutor = new Tutor("Tutor", "tutor@test.com", "Bio", 50, tutorId);
        tutor.AddAvailability(new DateRange(new DateTime(2026, 11, 2, 8, 0, 0), new DateTime(2026, 11, 2, 18, 0, 0)));
        tutorRepo.Add(tutor);
        var student = new Student(studentId, "Student", "student@test.com");
        var pastSession = new Session(StaticPastSession1Id, StaticTutorId, studentId, new DateRange(new DateTime(2026, 11, 1, 10, 0, 0), new DateTime(2026, 11, 1, 11, 0, 0)));
        student.AddSession(pastSession);
        sessionRepo.Add(pastSession);
        studentRepo.Add(student);
        var command = new BookSessionCommand(tutorId, studentId, new DateTime(2026, 11, 2, 10, 0, 0), new DateTime(2026, 11, 2, 11, 0, 0));

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeTrue();
        student.Sessions.Should().HaveCount(2);
    }

    [Fact]
    public async Task Given_dbUpdateConcurrencyExceptionOnAdd_When_handlingBookSession_Then_returnsConflictError()
    {
        var sessionRepo = new FakeSessionRepository
        {
            AddBehavior = _ => throw new DbUpdateConcurrencyException("Concurrency conflict")
        };
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, new FakeMeetingService());
        var tutorId = StaticTutorId;
        var studentId = StaticStudentId;
        var tutor = new Tutor("Tutor", "tutor@test.com", "Bio", 50, tutorId);
        tutor.AddAvailability(new DateRange(new DateTime(2026, 11, 2, 10, 0, 0), new DateTime(2026, 11, 2, 12, 0, 0)));
        tutorRepo.Add(tutor);
        var student = new Student(studentId, "Student", "student@test.com");
        studentRepo.Add(student);
        var command = new BookSessionCommand(tutorId, studentId, new DateTime(2026, 11, 2, 10, 0, 0), new DateTime(2026, 11, 2, 11, 0, 0));

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("Session.Conflict");
    }

    [Fact]
    public async Task Given_invalidOperationExceptionOnAdd_When_handlingBookSession_Then_returnsConflictError()
    {
        var sessionRepo = new FakeSessionRepository
        {
            AddBehavior = _ => throw new InvalidOperationException("Duplicate session key")
        };
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, new FakeMeetingService());
        var tutorId = StaticTutorId;
        var studentId = StaticStudentId;
        var tutor = new Tutor("Tutor", "tutor@test.com", "Bio", 50, tutorId);
        tutor.AddAvailability(new DateRange(new DateTime(2026, 11, 2, 10, 0, 0), new DateTime(2026, 11, 2, 12, 0, 0)));
        tutorRepo.Add(tutor);
        var student = new Student(studentId, "Student", "student@test.com");
        studentRepo.Add(student);
        var command = new BookSessionCommand(tutorId, studentId, new DateTime(2026, 11, 2, 10, 0, 0), new DateTime(2026, 11, 2, 11, 0, 0));

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Conflict);
        result.Error.Code.Should().Be("Session.Conflict");
    }

    private static (BookSessionCommandHandler Handler, FakeSessionRepository Sessions, FakeMeetingService Meetings, DateTime Start, DateTime End) CreateBookableSetup()
    {
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var start = new DateTime(2026, 11, 2, 10, 0, 0);
        var end = start.AddHours(1);
        var tutor = new Tutor("Tutor Name", "tutor@test.com", "Bio", 50, StaticTutorId);
        tutor.AddAvailability(new DateRange(start, end));
        tutorRepo.Add(tutor);
        studentRepo.Add(new Student(StaticStudentId, "Student Name", "student@test.com"));
        var sessionRepo = new FakeSessionRepository();
        var meetings = new FakeMeetingService();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, meetings);
        return (handler, sessionRepo, meetings, start, end);
    }

    [Fact]
    public async Task Given_onlineCommand_When_handlingBookSession_Then_attachesGeneratedMeetingLink()
    {
        var (handler, sessions, meetings, start, end) = CreateBookableSetup();
        var command = new BookSessionCommand(StaticTutorId, StaticStudentId, start, end, Subject: "Algebra", Type: SessionType.Online);

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeTrue();
        result.Value.Type.Should().Be(SessionType.Online);
        result.Value.MeetingLink.Should().Be(FakeMeetingService.LinkFor(result.Value.Id));
        sessions.GetById(result.Value.Id)!.MeetingLink.Should().Be(result.Value.MeetingLink);
        meetings.Calls.Should().ContainSingle().Which.Should().Be((result.Value.Id, "TutorMatch: Algebra", start, end));
        result.Value.LocationName.Should().BeNull();
    }

    [Fact]
    public async Task Given_physicalCommandWithLocation_When_handlingBookSession_Then_returnsLocationWithoutMeetingLink()
    {
        var (handler, _, meetings, start, end) = CreateBookableSetup();
        var command = new BookSessionCommand(StaticTutorId, StaticStudentId, start, end,
            Type: SessionType.Physical, LocationName: "Campus UPT Corp B, Sala B224", Latitude: 45.7472, Longitude: 21.2264);

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeTrue();
        result.Value.Type.Should().Be(SessionType.Physical);
        result.Value.LocationName.Should().Be("Campus UPT Corp B, Sala B224");
        result.Value.Latitude.Should().Be(45.7472);
        result.Value.Longitude.Should().Be(21.2264);
        result.Value.MeetingLink.Should().BeNull();
        meetings.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task Given_physicalCommandWithoutCoordinates_When_handlingBookSession_Then_returnsValidationErrorAndSavesNothing()
    {
        var (handler, sessions, _, start, end) = CreateBookableSetup();
        var command = new BookSessionCommand(StaticTutorId, StaticStudentId, start, end,
            Type: SessionType.Physical, LocationName: "Sala B224");

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Code.Should().Be("Session.Validation");
        result.Error.Description.Should().Contain("Latitude and Longitude");
        sessions.GetAll().Should().BeEmpty();
    }

    [Fact]
    public async Task Given_physicalCommandWithoutLocation_When_handlingBookSession_Then_returnsValidationError()
    {
        var (handler, _, _, start, end) = CreateBookableSetup();
        var command = new BookSessionCommand(StaticTutorId, StaticStudentId, start, end, Type: SessionType.Physical);

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
        result.Error.Code.Should().Be("Session.Validation");
    }

    [Fact]
    public async Task Given_physicalCommandWithInvalidCoordinates_When_handlingBookSession_Then_returnsValidationError()
    {
        var (handler, _, _, start, end) = CreateBookableSetup();
        var command = new BookSessionCommand(StaticTutorId, StaticStudentId, start, end,
            Type: SessionType.Physical, LocationName: "Sala B224", Latitude: 200, Longitude: 21);

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Validation);
    }

    [Fact]
    public async Task Given_meetingServiceFails_When_handlingOnlineBooking_Then_returnsFailureAndRemovesSession()
    {
        var (handler, sessions, meetings, start, end) = CreateBookableSetup();
        meetings.FailWith = new HttpRequestException("Google unavailable");
        var command = new BookSessionCommand(StaticTutorId, StaticStudentId, start, end, Type: SessionType.Online);

        var result = await handler.HandleAsync(command);

        result.IsSuccess.Should().BeFalse();
        result.Error.Type.Should().Be(ErrorType.Failure);
        result.Error.Code.Should().Be("Session.MeetingLinkFailed");
        sessions.GetAll().Should().BeEmpty();
    }

    [Fact]
    public async Task Given_meetingServiceTimesOut_When_handlingOnlineBooking_Then_returnsFailureAndRemovesSession()
    {
        var (handler, sessions, meetings, start, end) = CreateBookableSetup();
        meetings.FailWith = new TaskCanceledException("Meet API timeout");
        var command = new BookSessionCommand(StaticTutorId, StaticStudentId, start, end, Type: SessionType.Online);

        var result = await handler.HandleAsync(command);

        result.Error.Code.Should().Be("Session.MeetingLinkFailed");
        sessions.GetAll().Should().BeEmpty();
    }

    [Fact]
    public async Task Given_meetingServiceFailedOnce_When_anotherStudentBooksSameSlot_Then_tutorSlotWasFreedAndBookingSucceeds()
    {
        var sessionRepo = new FakeSessionRepository();
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var meetings = new FakeMeetingService();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, meetings);
        var start = new DateTime(2026, 11, 2, 10, 0, 0);
        var end = start.AddHours(1);
        var tutor = new Tutor("Tutor", "tutor@test.com", "Bio", 50, StaticTutorId);
        tutor.AddAvailability(new DateRange(start, end));
        tutorRepo.Add(tutor);
        studentRepo.Add(new Student(StaticStudentId, "Student 1", "student1@test.com"));
        studentRepo.Add(new Student(StaticOtherStudentId, "Student 2", "student2@test.com"));
        meetings.FailWith = new HttpRequestException("Google unavailable");
        await handler.HandleAsync(new BookSessionCommand(StaticTutorId, StaticStudentId, start, end, Type: SessionType.Online));
        meetings.FailWith = null;

        var result = await handler.HandleAsync(new BookSessionCommand(StaticTutorId, StaticOtherStudentId, start, end, Type: SessionType.Online));

        result.IsSuccess.Should().BeTrue();
        result.Value.MeetingLink.Should().Be(FakeMeetingService.LinkFor(result.Value.Id));
        sessionRepo.GetAll().Should().ContainSingle().Which.Id.Should().Be(result.Value.Id);
    }

    [Fact]
    public async Task Given_onlineCommandWithoutSubject_When_handlingBookSession_Then_usesDefaultMeetingTopic()
    {
        var (handler, _, meetings, start, end) = CreateBookableSetup();
        var command = new BookSessionCommand(StaticTutorId, StaticStudentId, start, end, Type: SessionType.Online);

        await handler.HandleAsync(command);

        meetings.Calls.Should().ContainSingle().Which.Topic.Should().Be("Sesiune TutorMatch");
    }

    [Fact]
    public async Task Given_physicalCommandWithOnlyLatitude_When_handlingBookSession_Then_returnsValidationError()
    {
        var (handler, sessions, _, start, end) = CreateBookableSetup();
        var command = new BookSessionCommand(StaticTutorId, StaticStudentId, start, end,
            Type: SessionType.Physical, LocationName: "Sala B224", Latitude: 45.7);

        var result = await handler.HandleAsync(command);

        result.Error.Code.Should().Be("Session.Validation");
        result.Error.Description.Should().Contain("Latitude and Longitude");
        sessions.GetAll().Should().BeEmpty();
    }

    [Fact]
    public async Task Given_tutorHasCancelledSessionOnSameSlot_When_handlingBookSession_Then_R1DoesNotBlockBooking()
    {
        var (handler, sessions, _, start, end) = CreateBookableSetup();
        var cancelled = new Session(StaticPastSession1Id, StaticTutorId, StaticOtherStudentId, new DateRange(start, end));
        cancelled.Cancel();
        sessions.Add(cancelled);

        var result = await handler.HandleAsync(new BookSessionCommand(StaticTutorId, StaticStudentId, start, end));

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public async Task Given_tutorSessionEndingWhenNewOneStarts_When_handlingBookSession_Then_adjacentSlotIsNotAnOverlap()
    {
        var sessionRepo = new FakeSessionRepository();
        var tutorRepo = new FakeTutorRepository();
        var studentRepo = new FakeStudentRepository();
        var handler = new BookSessionCommandHandler(sessionRepo, tutorRepo, studentRepo, new FakeMeetingService());
        var tutor = new Tutor("Tutor", "tutor@test.com", "Bio", 50, StaticTutorId);
        tutor.AddAvailability(new DateRange(new DateTime(2026, 11, 2, 8, 0, 0), new DateTime(2026, 11, 2, 18, 0, 0)));
        tutorRepo.Add(tutor);
        studentRepo.Add(new Student(StaticStudentId, "Student", "student@test.com"));
        sessionRepo.Add(new Session(StaticPastSession1Id, StaticTutorId, StaticOtherStudentId,
            new DateRange(new DateTime(2026, 11, 2, 9, 0, 0), new DateTime(2026, 11, 2, 10, 0, 0))));

        var result = await handler.HandleAsync(new BookSessionCommand(StaticTutorId, StaticStudentId,
            new DateTime(2026, 11, 2, 10, 0, 0), new DateTime(2026, 11, 2, 11, 0, 0)));

        result.IsSuccess.Should().BeTrue();
        sessionRepo.GetAll().Should().HaveCount(2);
    }
}
