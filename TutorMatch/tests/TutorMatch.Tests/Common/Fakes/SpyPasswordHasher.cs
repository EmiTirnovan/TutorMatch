using TutorMatch.Api.Domain.Users;

namespace TutorMatch.Tests.Common.Fakes;

public class SpyPasswordHasher : IPasswordHasher
{
    private readonly Func<string, string, bool> _verifyBehavior;

    public SpyPasswordHasher(Func<string, string, bool>? verifyBehavior = null)
    {
        _verifyBehavior = verifyBehavior ?? ((password, hash) => hash == $"hash:{password}");
    }

    public int VerifyCallCount { get; private set; }
    public string? LastVerifiedPassword { get; private set; }
    public string? LastVerifiedHash { get; private set; }

    public string HashPassword(string password) => $"hash:{password}";

    public bool VerifyPassword(string password, string passwordHash)
    {
        VerifyCallCount++;
        LastVerifiedPassword = password;
        LastVerifiedHash = passwordHash;
        return _verifyBehavior(password, passwordHash);
    }
}
