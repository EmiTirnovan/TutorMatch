namespace TutorMatch.Api.Infrastructure.Security;

public record GoogleUserInfo(string GoogleId, string Email, string Name, bool EmailVerified = true);

public interface IGoogleAuthService
{
    Task<GoogleUserInfo> ValidateTokenAsync(string idToken, CancellationToken cancellationToken = default);
}
