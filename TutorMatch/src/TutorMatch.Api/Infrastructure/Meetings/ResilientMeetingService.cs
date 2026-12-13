using Microsoft.Extensions.Logging;
using TutorMatch.Api.Domain.Sessions;

namespace TutorMatch.Api.Infrastructure.Meetings;

/// <summary>
/// Tries the primary meeting provider (Google Meet) first and gracefully falls back
/// to the secondary provider (Jitsi) when Google Meet OAuth or API calls fail,
/// preventing online bookings from failing with HTTP 500 during provider outages
/// or expired Testing-mode OAuth refresh tokens.
/// </summary>
public sealed class ResilientMeetingService : IMeetingService
{
    private readonly IMeetingService _primary;
    private readonly IMeetingService _fallback;
    private readonly ILogger<ResilientMeetingService>? _logger;

    public ResilientMeetingService(
        IMeetingService primary,
        IMeetingService fallback,
        ILogger<ResilientMeetingService>? logger = null)
    {
        _primary = primary ?? throw new ArgumentNullException(nameof(primary));
        _fallback = fallback ?? throw new ArgumentNullException(nameof(fallback));
        _logger = logger;
    }

    public async Task<string> GenerateMeetingLinkAsync(Guid sessionId, string topic, DateTime start, DateTime end)
    {
        try
        {
            return await _primary.GenerateMeetingLinkAsync(sessionId, topic, start, end);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            _logger?.LogWarning(
                ex,
                "Primary meeting provider failed for session {SessionId}; falling back to Jitsi meeting room.",
                sessionId);

            return await _fallback.GenerateMeetingLinkAsync(sessionId, topic, start, end);
        }
    }
}
