using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Common;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Domain.Students;
using TutorMatch.Api.Domain.Tutors;

namespace TutorMatch.Api.Features.Sessions.BookSession;

public class BookSessionCommandHandler : ICommandHandler<BookSessionCommand, Result<BookSessionResponse>>
{
    private static readonly SemaphoreSlim _semaphore = new(1, 1);

    private readonly ISessionRepository _sessionRepository;
    private readonly ITutorRepository _tutorRepository;
    private readonly IStudentRepository _studentRepository;
    private readonly IMeetingService _meetingService;

    public BookSessionCommandHandler(
        ISessionRepository sessionRepository,
        ITutorRepository tutorRepository,
        IStudentRepository studentRepository,
        IMeetingService meetingService)
    {
        _meetingService = meetingService;
        _sessionRepository = sessionRepository;
        _tutorRepository = tutorRepository;
        _studentRepository = studentRepository;
    }

    public async Task<Result<BookSessionResponse>> HandleAsync(
        BookSessionCommand command,
        CancellationToken cancellationToken = default)
    {
        var interval = ValidateRequest(command);
        if (interval.IsFailure)
        {
            return Result<BookSessionResponse>.Failure(interval.Error);
        }

        var student = LoadAvailableParticipants(command, interval.Value);
        if (student.IsFailure)
        {
            return Result<BookSessionResponse>.Failure(student.Error);
        }

        var booked = await ReserveSlotAsync(command, interval.Value, student.Value, cancellationToken);
        if (booked.IsFailure)
        {
            return Result<BookSessionResponse>.Failure(booked.Error);
        }

        // Outside the lock: a slow external call must not block other bookings.
        var session = booked.Value;
        if (session.Type == SessionType.Online)
        {
            var linkError = await AttachMeetingLinkAsync(session);
            if (linkError is not null)
            {
                return Result<BookSessionResponse>.Failure(linkError);
            }
        }

        return Result<BookSessionResponse>.Success(ToResponse(session));
    }

    /// <summary>Step 1: identity, session type (Online vs Physical) and the time interval.</summary>
    private static Result<DateRange> ValidateRequest(BookSessionCommand command)
    {
        if (command.TutorId == Guid.Empty || command.StudentId == Guid.Empty)
        {
            return Result<DateRange>.Failure(
                Error.Validation("Session.Validation", "TutorId and StudentId must be valid GUIDs."));
        }

        var locationError = ValidatePhysicalLocation(command);
        if (locationError is not null)
        {
            return Result<DateRange>.Failure(locationError);
        }

        try
        {
            return Result<DateRange>.Success(new DateRange(command.StartTime, command.EndTime));
        }
        catch (ArgumentException ex)
        {
            return Result<DateRange>.Failure(Error.Validation("Session.Validation", ex.Message));
        }
    }

    private static Error? ValidatePhysicalLocation(BookSessionCommand command)
    {
        if (command.Type != SessionType.Physical)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(command.LocationName))
        {
            return Error.Validation("Session.Validation", "LocationName is required for physical sessions.");
        }

        // The frontend pins every physical address on the map; requiring the pin here stops API callers skipping it.
        return command.Latitude is null || command.Longitude is null
            ? Error.Validation("Session.Validation", "Latitude and Longitude are required for physical sessions.")
            : null;
    }

    /// <summary>Step 2: the tutor and student exist and the interval fits the tutor's availability.</summary>
    private Result<Student> LoadAvailableParticipants(BookSessionCommand command, DateRange interval)
    {
        var tutor = _tutorRepository.GetById(command.TutorId);
        if (tutor is null)
        {
            return Result<Student>.Failure(
                Error.NotFound("Tutor.NotFound", $"Tutor with ID '{command.TutorId}' was not found."));
        }

        var student = _studentRepository.GetById(command.StudentId);
        if (student is null)
        {
            return Result<Student>.Failure(
                Error.NotFound("Student.NotFound", $"Student with ID '{command.StudentId}' was not found."));
        }

        if (!tutor.IsAvailableDuring(interval))
        {
            return Result<Student>.Failure(
                Error.Validation("Session.Validation", "Intervalul solicitat nu se incadreaza in disponibilitatea tutorelui."));
        }

        return Result<Student>.Success(student);
    }

    /// <summary>Step 3: under the lock, enforce R1, create the session through the student aggregate and persist it.</summary>
    private async Task<Result<Session>> ReserveSlotAsync(
        BookSessionCommand command,
        DateRange interval,
        Student student,
        CancellationToken cancellationToken)
    {
        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            var allSessions = _sessionRepository.GetAll();
            if (HasTutorOverlap(allSessions, command.TutorId, interval))
            {
                return Result<Session>.Failure(
                    Error.Conflict("Session.Conflict", "The selected slot overlaps another session of this tutor."));
            }

            SyncStudentSessions(student, allSessions);

            var created = CreateSession(command, interval, student);
            if (created.IsFailure)
            {
                return created;
            }

            var saveError = Persist(created.Value);
            return saveError is null ? created : Result<Session>.Failure(saveError);
        }
        finally
        {
            _semaphore.Release();
        }
    }

    /// <summary>R1: a tutor cannot have two booked sessions that overlap.</summary>
    private static bool HasTutorOverlap(IEnumerable<Session> sessions, Guid tutorId, DateRange interval) =>
        sessions.Any(s =>
            s.TutorId == tutorId &&
            s.Status == SessionStatus.Booked &&
            s.Interval.Overlaps(interval));

    /// <summary>Loads the student's stored sessions into the aggregate so its invariants see them.</summary>
    private static void SyncStudentSessions(Student student, IEnumerable<Session> allSessions)
    {
        var missing = allSessions
            .Where(s => s.StudentId == student.Id)
            .Where(s => !student.Sessions.Any(existing => existing.Id == s.Id))
            .ToList();

        foreach (var session in missing)
        {
            student.AddSession(session);
        }
    }

    private static Result<Session> CreateSession(BookSessionCommand command, DateRange interval, Student student)
    {
        try
        {
            return Result<Session>.Success(student.BookSession(
                command.TutorId,
                interval,
                command.Subject,
                command.Notes,
                command.Type,
                null, // MeetingLink is attached after the session is saved
                command.LocationName,
                command.Latitude,
                command.Longitude));
        }
        catch (ArgumentException ex)
        {
            return Result<Session>.Failure(Error.Validation("Session.Validation", ex.Message));
        }
        catch (DailySessionLimitExceededException ex)
        {
            // R4 is a 400 with its own code so the UI can tell it apart from a slot conflict.
            return Result<Session>.Failure(Error.Validation("Session.DailyLimit", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Result<Session>.Failure(Error.Conflict("Session.Conflict", ex.Message));
        }
    }

    /// <summary>Saves the session; a Session.Version concurrency conflict means another request took the slot.</summary>
    private Error? Persist(Session session)
    {
        try
        {
            _sessionRepository.Add(session);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            return Error.Conflict("Session.Conflict", "The slot was booked by another request at the same time.");
        }
        catch (InvalidOperationException ex)
        {
            return Error.Conflict("Session.Conflict", ex.Message);
        }
    }

    /// <summary>Step 4: generate the online meeting link, or undo the booking so the slot is freed.</summary>
    private async Task<Error?> AttachMeetingLinkAsync(Session session)
    {
        try
        {
            var topic = string.IsNullOrWhiteSpace(session.Subject) ? "Sesiune TutorMatch" : $"TutorMatch: {session.Subject}";
            var link = await _meetingService.GenerateMeetingLinkAsync(session.Id, topic, session.StartTime, session.EndTime);
            session.AttachMeetingLink(link);
            _sessionRepository.Update(session);
            return null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or ArgumentException)
        {
            // An online session without a link is unusable: undo the booking so the slot is freed.
            _sessionRepository.Delete(session.Id);
            return Error.Failure("Session.MeetingLinkFailed", "The meeting link could not be created. The booking was cancelled, please try again.");
        }
    }

    private static BookSessionResponse ToResponse(Session session) => new(
        session.Id,
        session.TutorId,
        session.StudentId,
        session.StartTime,
        session.EndTime,
        session.Status,
        session.Version,
        session.Subject,
        session.Notes,
        session.Type,
        session.MeetingLink,
        session.LocationName,
        session.Latitude,
        session.Longitude);
}
