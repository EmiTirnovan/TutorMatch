using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using TutorMatch.Api.Infrastructure.Security;

namespace TutorMatch.Api.Infrastructure.Extensions;

public static class AuthenticationExtensions
{
    public static IServiceCollection AddJwtAuthentication(
        this IServiceCollection services,
        IConfiguration configuration,
        IHostEnvironment environment)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<GoogleAuthOptions>(configuration.GetSection(GoogleAuthOptions.SectionName));

        var jwtOptions = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
        ValidateJwtSecret(jwtOptions, environment);

        var keyBytes = Encoding.UTF8.GetBytes(jwtOptions.SecretKey);

        services.AddAuthentication(options =>
        {
            options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
            options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
        })
        .AddJwtBearer(options =>
        {
            options.MapInboundClaims = false;
            options.RequireHttpsMetadata = !environment.IsDevelopment();
            options.SaveToken = true;
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKey = new SymmetricSecurityKey(keyBytes),
                ValidateIssuer = true,
                ValidIssuer = jwtOptions.Issuer,
                ValidateAudience = true,
                ValidAudience = jwtOptions.Audience,
                ValidateLifetime = true,
                ClockSkew = TimeSpan.Zero,
                NameClaimType = "name",
                RoleClaimType = "role"
            };
        });

        services.AddAuthorization();

        return services;
    }

    public static void ValidateJwtSecret(JwtOptions jwtOptions, IHostEnvironment environment)
    {
        if (environment.IsDevelopment())
        {
            return;
        }

        var defaultDevSecret = new JwtOptions().SecretKey;
        if (string.IsNullOrWhiteSpace(jwtOptions.SecretKey) ||
            jwtOptions.SecretKey.Length < 32 ||
            string.Equals(jwtOptions.SecretKey, defaultDevSecret, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "Jwt:SecretKey must be explicitly configured with a strong secret of at least 32 characters in non-Development environments.");
        }
    }
}
