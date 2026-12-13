using TutorMatch.Api.Domain.Users;

namespace TutorMatch.Tests.Common.Fakes;

public class FakeRefreshTokenRepository : IRefreshTokenRepository
{
    private readonly Dictionary<Guid, RefreshToken> _tokens = new();

    public void Add(RefreshToken refreshToken)
    {
        _tokens[refreshToken.Id] = refreshToken;
    }

    public RefreshToken? GetByTokenHash(string tokenHash)
    {
        if (string.IsNullOrWhiteSpace(tokenHash))
        {
            return null;
        }

        var trimmed = tokenHash.Trim();
        return _tokens.Values.FirstOrDefault(t => t.TokenHash == trimmed);
    }

    public IReadOnlyList<RefreshToken> GetByUserId(Guid userId)
    {
        return _tokens.Values.Where(t => t.UserId == userId).ToList().AsReadOnly();
    }

    public void Update(RefreshToken refreshToken)
    {
        _tokens[refreshToken.Id] = refreshToken;
    }

    public void RevokeAllForUser(Guid userId, DateTime revokedAt)
    {
        foreach (var token in _tokens.Values.Where(t => t.UserId == userId && !t.IsRevoked))
        {
            token.Revoke(revokedAt);
        }
    }
}
