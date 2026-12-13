namespace TutorMatch.Api.Infrastructure.Meetings;

[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class GoogleMeetOptions
{
    public const string SectionName = "GoogleMeet";

    public string? ClientId { get; set; }
    public string? ClientSecret { get; set; }
    public string? RefreshToken { get; set; }
    public string CalendarId { get; set; } = "primary";

    /// <summary>
    /// When true, falls back to Jitsi if Google Meet OAuth / API fails (for example,
    /// when a Testing-mode Google OAuth refresh token expires after 7 days) instead of
    /// failing online bookings with HTTP 500.
    /// </summary>
    public bool FallbackToJitsiOnFailure { get; set; } = true;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ClientId) &&
        !string.IsNullOrWhiteSpace(ClientSecret) &&
        !string.IsNullOrWhiteSpace(RefreshToken);
}
