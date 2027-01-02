using System.Data.Common;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Api.Domain.Reports;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Domain.Students;
using TutorMatch.Api.Domain.Tutors;
using TutorMatch.Api.Domain.Users;
using TutorMatch.Api.Infrastructure.Meetings;
using TutorMatch.Api.Infrastructure.Persistence;
using TutorMatch.Api.Infrastructure.Persistence.Repositories;
using TutorMatch.Api.Infrastructure.Security;
using TutorMatch.Api.Infrastructure.Sessions;
using TutorMatch.Api.Infrastructure.Students;
using TutorMatch.Api.Infrastructure.Tutors;

namespace TutorMatch.Api.Infrastructure;

// Dependency injection registration is infrastructure glue and is excluded from unit-test coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public static class DependencyInjection
{
    // Environment-aware persistence registration (SQLite for local/dev, Azure SQL / SQL Server for production)
    public static IServiceCollection AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var provider = configuration["Database:Provider"] ?? "Sqlite";

        if (string.Equals(provider, "SqlServer", StringComparison.OrdinalIgnoreCase))
        {
            var sqlServerConnectionString = configuration.GetConnectionString("DefaultConnection");
            if (string.IsNullOrWhiteSpace(sqlServerConnectionString))
            {
                throw new InvalidOperationException(
                    "ConnectionStrings:DefaultConnection must be configured when Database:Provider is set to SqlServer.");
            }

            services.AddDbContext<SqlServerTutorMatchDbContext>(options =>
            {
                options.UseSqlServer(sqlServerConnectionString, sqlOptions =>
                {
                    sqlOptions.MigrationsAssembly(typeof(SqlServerTutorMatchDbContext).Assembly.FullName);
                    sqlOptions.CommandTimeout(60);
                    // Handles Azure SQL Serverless auto-pause wake-up and transient cloud errors
                    sqlOptions.EnableRetryOnFailure(
                        maxRetryCount: 5,
                        maxRetryDelay: TimeSpan.FromSeconds(15),
                        errorNumbersToAdd: null);
                });
            });

            services.AddScoped<TutorMatchDbContext>(sp =>
                sp.GetRequiredService<SqlServerTutorMatchDbContext>());

            RegisterCommonServices(services);
            return services;
        }

        var sqliteConnectionString = configuration.GetConnectionString("DefaultConnection") ?? "Data Source=tutormatch.db";
        return services.AddSqliteRepositories(sqliteConnectionString);
    }

    // Production/local SQLite persistence registration
    public static IServiceCollection AddSqliteRepositories(
        this IServiceCollection services,
        string connectionString = "Data Source=tutormatch.db")
    {
        services.AddDbContext<TutorMatchDbContext>(options =>
        {
            options.UseSqlite(connectionString);
        });

        RegisterCommonServices(services);
        return services;
    }

    private static void RegisterCommonServices(IServiceCollection services)
    {
        services.AddScoped<IUserRepository, SqliteUserRepository>();
        services.AddScoped<IRefreshTokenRepository, SqliteRefreshTokenRepository>();
        services.AddScoped<ITutorRepository, SqliteTutorRepository>();
        services.AddScoped<ISessionRepository, SqliteSessionRepository>();
        services.AddScoped<IStudentRepository, SqliteStudentRepository>();
        services.AddScoped<IRatingRepository, SqliteRatingRepository>();
        services.AddScoped<ITutorReportRepository, SqliteTutorReportRepository>();

        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddSingleton<IRefreshTokenGenerator, RefreshTokenGenerator>();
        services.AddScoped<IRefreshTokenService, RefreshTokenService>();
        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<IGoogleAuthService, GoogleAuthService>();
    }

    // Google Meet when credentials are configured (user-secrets / env vars), otherwise the Jitsi fallback.
    public static IServiceCollection AddMeetingService(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection(GoogleMeetOptions.SectionName);
        var options = section.Get<GoogleMeetOptions>() ?? new GoogleMeetOptions();

        if (!options.IsConfigured)
        {
            services.AddSingleton<IMeetingService, JitsiMeetingService>();
            return services;
        }

        services.Configure<GoogleMeetOptions>(section);
        services.AddHttpClient(GoogleMeetService.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(15));
        services.AddScoped<GoogleMeetService>();
        services.AddSingleton<JitsiMeetingService>();

        if (options.FallbackToJitsiOnFailure)
        {
            services.AddScoped<IMeetingService>(sp => new ResilientMeetingService(
                sp.GetRequiredService<GoogleMeetService>(),
                sp.GetRequiredService<JitsiMeetingService>(),
                sp.GetService<Microsoft.Extensions.Logging.ILogger<ResilientMeetingService>>()));
        }
        else
        {
            services.AddScoped<IMeetingService>(sp => sp.GetRequiredService<GoogleMeetService>());
        }

        return services;
    }

    // SQLite in-memory persistence registration for integration testing
    public static IServiceCollection AddSqliteInMemoryRepositories(
        this IServiceCollection services,
        DbConnection? keepAliveConnection = null)
    {
        if (keepAliveConnection is null)
        {
            var connection = new SqliteConnection("Data Source=:memory:");
            connection.Open();
            services.AddSingleton<DbConnection>(connection);
            services.AddDbContext<TutorMatchDbContext>((sp, options) =>
            {
                var conn = sp.GetRequiredService<DbConnection>();
                options.UseSqlite(conn);
            });
        }
        else
        {
            services.AddSingleton(keepAliveConnection);
            services.AddDbContext<TutorMatchDbContext>(options =>
            {
                options.UseSqlite(keepAliveConnection);
            });
        }

        services.AddScoped<IUserRepository, SqliteUserRepository>();
        services.AddScoped<IRefreshTokenRepository, SqliteRefreshTokenRepository>();
        services.AddScoped<ITutorRepository, SqliteTutorRepository>();
        services.AddScoped<ISessionRepository, SqliteSessionRepository>();
        services.AddScoped<IStudentRepository, SqliteStudentRepository>();
        services.AddScoped<IRatingRepository, SqliteRatingRepository>();
        services.AddScoped<ITutorReportRepository, SqliteTutorReportRepository>();

        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddSingleton<IRefreshTokenGenerator, RefreshTokenGenerator>();
        services.AddScoped<IRefreshTokenService, RefreshTokenService>();
        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();
        services.AddScoped<IGoogleAuthService, GoogleAuthService>();

        return services;
    }

    // Kept for backward compatibility with existing in-memory test suites
    [Obsolete("Use AddSqliteRepositories instead. Retained for in-memory test compatibility.")]
    public static IServiceCollection AddSessionInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<ISessionRepository, InMemorySessionRepository>();
        services.AddSingleton<IStudentRepository, InMemoryStudentRepository>();
        return services;
    }

    // Kept for backward compatibility with existing in-memory test suites
    [Obsolete("Use AddSqliteRepositories instead. Retained for in-memory test compatibility.")]
    public static IServiceCollection AddTutorInfrastructure(this IServiceCollection services)
    {
        services.AddSingleton<ITutorRepository, InMemoryTutorRepository>();
        return services;
    }
}
