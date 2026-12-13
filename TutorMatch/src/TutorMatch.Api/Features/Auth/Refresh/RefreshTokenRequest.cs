namespace TutorMatch.Api.Features.Auth.Refresh;

// DTOs and messages contain no business logic and are excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record RefreshTokenRequest(string RefreshToken);
