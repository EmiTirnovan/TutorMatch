namespace TutorMatch.Api.Domain.Users;

public interface IRefreshTokenRepository
{
    void Add(RefreshToken refreshToken);
    RefreshToken? GetByTokenHash(string tokenHash);
    IReadOnlyList<RefreshToken> GetByUserId(Guid userId);
    void Update(RefreshToken refreshToken);
    void RevokeAllForUser(Guid userId, DateTime revokedAt);
}
