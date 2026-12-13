using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Domain.Users;

namespace TutorMatch.Api.Infrastructure.Persistence.Repositories;

public class SqliteRefreshTokenRepository : IRefreshTokenRepository
{
    private readonly TutorMatchDbContext _dbContext;

    public SqliteRefreshTokenRepository(TutorMatchDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public void Add(RefreshToken refreshToken)
    {
        _dbContext.RefreshTokens.Add(refreshToken);
        _dbContext.SaveChanges();
    }

    public RefreshToken? GetByTokenHash(string tokenHash)
    {
        if (string.IsNullOrWhiteSpace(tokenHash))
        {
            return null;
        }

        var trimmedHash = tokenHash.Trim();
        return _dbContext.RefreshTokens.FirstOrDefault(rt => rt.TokenHash == trimmedHash);
    }

    public IReadOnlyList<RefreshToken> GetByUserId(Guid userId)
    {
        return _dbContext.RefreshTokens
            .AsNoTracking()
            .Where(rt => rt.UserId == userId)
            .ToList()
            .AsReadOnly();
    }

    public void Update(RefreshToken refreshToken)
    {
        _dbContext.RefreshTokens.Update(refreshToken);
        _dbContext.SaveChanges();
    }

    public void RevokeAllForUser(Guid userId, DateTime revokedAt)
    {
        var activeTokens = _dbContext.RefreshTokens
            .Where(rt => rt.UserId == userId && rt.RevokedAt == null)
            .ToList();

        if (activeTokens.Count == 0)
        {
            return;
        }

        foreach (var token in activeTokens)
        {
            token.Revoke(revokedAt);
        }

        _dbContext.SaveChanges();
    }
}
