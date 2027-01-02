using Microsoft.Extensions.Logging;
using TutorMatch.Api.Domain.Users;

namespace TutorMatch.Api.Infrastructure.Persistence;

public sealed class AdminSeedOptions
{
    public const string SectionName = "AdminSeed";
    public const int MinPasswordLength = 12;

    public string? Email { get; set; }
    public string? Password { get; set; }
    public string? FullName { get; set; }
}

public enum AdminSeedOutcome
{
    Created,
    AlreadyExists,
    NotConfigured,
    InvalidConfiguration,
    EmailBelongsToNonAdmin
}

/// <summary>
/// Creates the initial administrator from configuration (<c>AdminSeed:Email|Password|FullName</c>).
/// Idempotent: an existing account is never modified, and nothing is created when the configuration
/// is missing or invalid. The password is never logged.
/// </summary>
public static class AdminSeeder
{
    public static AdminSeedOutcome SeedIfConfigured(
        AdminSeedOptions options,
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(userRepository);
        ArgumentNullException.ThrowIfNull(passwordHasher);

        if (string.IsNullOrWhiteSpace(options.Email) &&
            string.IsNullOrWhiteSpace(options.Password) &&
            string.IsNullOrWhiteSpace(options.FullName))
        {
            return AdminSeedOutcome.NotConfigured;
        }

        if (string.IsNullOrWhiteSpace(options.Email) ||
            string.IsNullOrWhiteSpace(options.Password) ||
            string.IsNullOrWhiteSpace(options.FullName))
        {
            logger?.LogWarning(
                "Admin seeding skipped: AdminSeed:Email, AdminSeed:Password and AdminSeed:FullName must all be set.");
            return AdminSeedOutcome.InvalidConfiguration;
        }

        if (!options.Email.Contains('@'))
        {
            logger?.LogWarning("Admin seeding skipped: AdminSeed:Email is not a valid email address.");
            return AdminSeedOutcome.InvalidConfiguration;
        }

        var existing = userRepository.GetByEmail(options.Email);
        if (existing is not null)
        {
            if (UserRoles.IsAdmin(existing.Role))
            {
                return AdminSeedOutcome.AlreadyExists;
            }

            logger?.LogWarning(
                "Admin seeding skipped: an account with the configured AdminSeed:Email already exists and is not an administrator. It was left unchanged.");
            return AdminSeedOutcome.EmailBelongsToNonAdmin;
        }

        if (options.Password.Length < AdminSeedOptions.MinPasswordLength)
        {
            logger?.LogWarning(
                "Admin seeding skipped: AdminSeed:Password must be at least {MinLength} characters long.",
                AdminSeedOptions.MinPasswordLength);
            return AdminSeedOutcome.InvalidConfiguration;
        }

        User admin;
        try
        {
            admin = new User(
                Guid.NewGuid(),
                options.Email,
                passwordHasher.HashPassword(options.Password),
                options.FullName,
                UserRoles.Admin);
        }
        catch (ArgumentException ex)
        {
            logger?.LogWarning("Admin seeding skipped: invalid AdminSeed configuration ({Reason}).", ex.Message);
            return AdminSeedOutcome.InvalidConfiguration;
        }

        userRepository.Add(admin);
        logger?.LogInformation("Initial administrator account created for {Email}.", admin.Email);
        return AdminSeedOutcome.Created;
    }
}
