namespace TutorMatch.Api.Features.Auth.Logout;

// DTOs and messages contain no business logic and are excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public record LogoutRequest(string RefreshToken);
