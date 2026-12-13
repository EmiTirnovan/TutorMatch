namespace TutorMatch.Api.Infrastructure.Security;

// DTO contains no business logic and is excluded from unit testing.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public sealed record IssuedRefreshToken(string Token, string TokenHash, DateTime ExpiresAt);

public interface IRefreshTokenService
{
    IssuedRefreshToken IssueToken(Guid userId);
}
