using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace TutorMatch.Api.Infrastructure.Security;

public class RefreshTokenGenerator : IRefreshTokenGenerator
{
    private const int TokenByteLength = 64;

    public string GenerateToken()
    {
        var randomBytes = RandomNumberGenerator.GetBytes(TokenByteLength);
        return Base64Url.EncodeToString(randomBytes);
    }

    public string HashToken(string token)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(token, nameof(token));

        var tokenBytes = Encoding.UTF8.GetBytes(token);
        var hashBytes = SHA256.HashData(tokenBytes);
        return Convert.ToHexStringLower(hashBytes);
    }
}
