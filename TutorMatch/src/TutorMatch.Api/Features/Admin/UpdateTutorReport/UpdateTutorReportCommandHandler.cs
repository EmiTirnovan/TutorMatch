using TutorMatch.Api.Common.Cqrs;
using TutorMatch.Api.Common.Results;
using TutorMatch.Api.Domain.Reports;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Features.Admin.Common;

namespace TutorMatch.Api.Features.Admin.UpdateTutorReport;

public class UpdateTutorReportCommandHandler
    : ICommandHandler<UpdateTutorReportCommand, Result<UpdateTutorReportResponse>>
{
    private readonly ITutorReportRepository _reportRepository;
    private readonly IUserRepository _userRepository;
    private readonly AccountSuspensionService _suspensionService;
    private readonly TimeProvider _timeProvider;

    public UpdateTutorReportCommandHandler(
        ITutorReportRepository reportRepository,
        IUserRepository userRepository,
        AccountSuspensionService suspensionService,
        TimeProvider timeProvider)
    {
        _reportRepository = reportRepository;
        _userRepository = userRepository;
        _suspensionService = suspensionService;
        _timeProvider = timeProvider;
    }

    public Task<Result<UpdateTutorReportResponse>> HandleAsync(
        UpdateTutorReportCommand command,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);
        return Task.FromResult(Handle(command));
    }

    private Result<UpdateTutorReportResponse> Handle(UpdateTutorReportCommand command)
    {
        if (!TryParseStatus(command.Status, out var status))
        {
            return Fail(Error.Validation(
                "Admin.InvalidReportStatus",
                "Status must be one of: UnderReview, Resolved, Dismissed."));
        }

        if (command.SuspendTutor && status is not (TutorReportStatus.Resolved or TutorReportStatus.UnderReview))
        {
            return Fail(Error.Validation(
                "Admin.SuspendRequiresActionableStatus",
                "A tutor can only be suspended while a report is UnderReview or Resolved."));
        }

        var report = _reportRepository.GetById(command.ReportId);
        if (report is null)
        {
            return Fail(Error.NotFound("Admin.ReportNotFound", $"Report with ID '{command.ReportId}' was not found."));
        }

        if (!report.IsActive)
        {
            return Fail(Error.Conflict(
                "Admin.ReportAlreadyClosed",
                $"The report is already {report.Status} and can no longer be changed."));
        }

        User? tutorUser = null;
        if (command.SuspendTutor)
        {
            tutorUser = _userRepository.GetById(report.TutorId);
            if (tutorUser is null)
            {
                return Fail(Error.NotFound("Admin.UserNotFound", "The reported tutor has no user account to suspend."));
            }

            if (UserRoles.IsAdmin(tutorUser.Role))
            {
                return Fail(Error.Validation("Admin.CannotSuspendAdmin", "Administrator accounts cannot be suspended."));
            }
        }

        var now = _timeProvider.GetUtcNow().UtcDateTime;

        // Suspension first: it is the safety-critical action and is idempotent if the request is retried.
        var tutorSuspended = false;
        if (tutorUser is not null)
        {
            if (tutorUser.IsSuspended)
            {
                tutorSuspended = true;
            }
            else
            {
                var suspension = _suspensionService.Suspend(
                    tutorUser, $"Suspended after moderation of tutor report {report.Id}.", now);
                if (suspension.IsFailure)
                {
                    return Result<UpdateTutorReportResponse>.Failure(suspension.Error);
                }

                tutorSuspended = true;
            }
        }

        try
        {
            report.Review(status, command.AdminNotes, command.AdminId, now);
        }
        catch (ArgumentException ex)
        {
            return Fail(Error.Validation("Admin.InvalidReportReview", ex.Message));
        }
        catch (InvalidOperationException ex)
        {
            return Fail(Error.Validation("Admin.InvalidReportReview", ex.Message));
        }

        _reportRepository.Update(report);

        return Result<UpdateTutorReportResponse>.Success(new UpdateTutorReportResponse(
            report.Id,
            report.Status.ToString(),
            report.AdminNotes,
            report.ReviewedAt,
            report.ReviewedByAdminId,
            tutorSuspended));
    }

    private static Result<UpdateTutorReportResponse> Fail(Error error) =>
        Result<UpdateTutorReportResponse>.Failure(error);

    // "Open" is intentionally not accepted: a moderated report cannot be reopened.
    private static bool TryParseStatus(string? value, out TutorReportStatus status)
    {
        status = default;
        if (string.IsNullOrWhiteSpace(value) ||
            !Enum.TryParse(value.Trim(), ignoreCase: true, out status) ||
            !Enum.IsDefined(status))
        {
            return false;
        }

        return status != TutorReportStatus.Open;
    }
}
