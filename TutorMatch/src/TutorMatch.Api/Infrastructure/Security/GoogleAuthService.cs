using Google.Apis.Auth;
using Microsoft.Extensions.Options;

namespace TutorMatch.Api.Infrastructure.Security;

public class GoogleAuthService : IGoogleAuthService
{
    private readonly GoogleAuthOptions _options;

    public GoogleAuthService(IOptions<GoogleAuthOptions> options)
    {
        _options = options.Value;
    }

    public async Task<GoogleUserInfo> ValidateTokenAsync(string idToken, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(idToken, nameof(idToken));

        if (string.IsNullOrWhiteSpace(_options.ClientId) ||
            _options.ClientId.Contains("YOUR_GOOGLE_CLIENT_ID", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Google OAuth ClientId is not configured on the server.");
        }

        var settings = new GoogleJsonWebSignature.ValidationSettings
        {
            Audience = new[] { _options.ClientId }
        };

        var payload = await GoogleJsonWebSignature.ValidateAsync(idToken, settings);

        if (!payload.EmailVerified)
        {
            throw new InvalidJwtException("Google account email is not verified.");
        }

        return new GoogleUserInfo(payload.Subject, payload.Email, payload.Name, payload.EmailVerified);
    }
}
