using System.Diagnostics.CodeAnalysis;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Infrastructure.Persistence;

namespace TutorMatch.Api.Infrastructure.Extensions;

[ExcludeFromCodeCoverage]
public static class DatabaseStartupExtensions
{
    public static WebApplication InitializeDatabase(this WebApplication app)
    {
        // Initialize database schema on startup using EF Core migrations on both SQLite and Azure SQL
        using var scope = app.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();
        var startupLogger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        DatabaseInitializer.Initialize(dbContext, startupLogger);

        // Idempotent initial administrator seeding from configuration (AdminSeed:Email|Password|FullName).
        var adminSeedOptions = app.Configuration.GetSection(AdminSeedOptions.SectionName).Get<AdminSeedOptions>() ?? new AdminSeedOptions();
        AdminSeeder.SeedIfConfigured(
            adminSeedOptions,
            scope.ServiceProvider.GetRequiredService<IUserRepository>(),
            scope.ServiceProvider.GetRequiredService<IPasswordHasher>(),
            startupLogger);

        // Optional idempotent demo data seeding for fresh cloud deployments (disabled by default)
        if (!app.Configuration.GetValue<bool>("DemoSeed:Enabled"))
        {
            return app;
        }

        var demoPassword = app.Configuration["DemoSeed:Password"];
        if (!string.IsNullOrWhiteSpace(demoPassword) && demoPassword.Length >= 8)
        {
            var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
            DemoDataSeeder.SeedIfEmpty(dbContext, passwordHasher, demoPassword);
        }

        return app;
    }
}
