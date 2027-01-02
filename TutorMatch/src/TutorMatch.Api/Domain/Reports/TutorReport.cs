using TutorMatch.Api.Domain.Common;

namespace TutorMatch.Api.Domain.Reports;

public enum TutorReportReason
{
    InappropriateBehavior,
    NoShow,
    MisleadingProfile,
    Spam,
    Other
}

public enum TutorReportStatus
{
    Open,
    UnderReview,
    Resolved,
    Dismissed
}

public class TutorReport
{
    public Guid Id { get; private set; }
    public Guid TutorId { get; private set; }
    public Guid ReporterUserId { get; private set; }
    public Guid? SessionId { get; private set; }
    public TutorReportReason Reason { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public TutorReportStatus Status { get; private set; }
    public string? AdminNotes { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? ReviewedAt { get; private set; }
    public Guid? ReviewedByAdminId { get; private set; }

    public bool IsActive => Status is TutorReportStatus.Open or TutorReportStatus.UnderReview;

    private TutorReport() { } // EF Core

    public TutorReport(
        Guid tutorId,
        Guid reporterUserId,
        TutorReportReason reason,
        string description,
        DateTime now,
        Guid? sessionId = null)
    {
        if (tutorId == Guid.Empty || reporterUserId == Guid.Empty)
        {
            throw new ArgumentException("Tutor and reporter IDs are required.");
        }

        if (tutorId == reporterUserId)
        {
            throw new ArgumentException("A user cannot report themselves.", nameof(reporterUserId));
        }

        if (sessionId == Guid.Empty)
        {
            throw new ArgumentException("Session ID cannot be empty when provided.", nameof(sessionId));
        }

        if (!Enum.IsDefined(reason))
        {
            throw new ArgumentException("Report reason is not valid.", nameof(reason));
        }

        var sanitizedDescription = InputSanitizer.ValidateAndSanitizeRequired(
            description, nameof(description), InputSanitizer.MaxReportDescriptionLength);

        if (sanitizedDescription.Length < InputSanitizer.MinReportDescriptionLength)
        {
            throw new ArgumentException(
                $"Description must be at least {InputSanitizer.MinReportDescriptionLength} characters long.",
                nameof(description));
        }

        Id = Guid.NewGuid();
        TutorId = tutorId;
        ReporterUserId = reporterUserId;
        SessionId = sessionId;
        Reason = reason;
        Description = sanitizedDescription;
        Status = TutorReportStatus.Open;
        CreatedAt = now;
    }

    public void Review(TutorReportStatus status, string? adminNotes, Guid adminId, DateTime now)
    {
        if (adminId == Guid.Empty)
        {
            throw new ArgumentException("Admin ID is required.", nameof(adminId));
        }

        if (!Enum.IsDefined(status))
        {
            throw new ArgumentException("Report status is not valid.", nameof(status));
        }

        if (status == TutorReportStatus.Open)
        {
            throw new InvalidOperationException("A reviewed report cannot be moved back to Open.");
        }

        AdminNotes = InputSanitizer.ValidateAndSanitizeOptional(
            adminNotes, nameof(adminNotes), InputSanitizer.MaxAdminNotesLength);
        Status = status;
        ReviewedAt = now;
        ReviewedByAdminId = adminId;
    }
}
