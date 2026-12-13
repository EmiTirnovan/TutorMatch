namespace TutorMatch.Api.Infrastructure.Security;

public interface IRefreshTokenGenerator
{
    string GenerateToken();
    string HashToken(string token);
}
