namespace TutorMatch.Api.Infrastructure.Security;

public class JwtOptions
{
    public const string SectionName = "Jwt";
    public const int DefaultExpirationMinutes = 60;
    public const int DefaultRefreshTokenExpirationDays = 7;

    public string Issuer { get; set; } = "TutorMatch";
    public string Audience { get; set; } = "TutorMatchClient";
    public string SecretKey { get; set; } = "SuperSecretKeyForTutorMatchDevelopment2026!MustBeAtLeast32BytesLong";
    public int ExpirationMinutes { get; set; } = DefaultExpirationMinutes;
    public int RefreshTokenExpirationDays { get; set; } = DefaultRefreshTokenExpirationDays;
}
