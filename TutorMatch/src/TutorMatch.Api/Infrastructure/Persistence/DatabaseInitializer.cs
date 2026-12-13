using System.Data;
using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace TutorMatch.Api.Infrastructure.Persistence;

/// <summary>
/// Initializes the relational database schema on startup using EF Core migrations
/// for both SQLite (local/dev) and SQL Server / Azure SQL (production), wrapped in
/// the configured execution strategy for transient fault resilience.
/// </summary>
public static class DatabaseInitializer
{
    public const string InitialSqlServerMigrationId = "20261213143836_InitialSqlServerCreate";
    public const string EfCoreProductVersion = "11.0.0";

    /// <summary>
    /// Idempotent SQL Server script that adopts a legacy schema previously created with
    /// <c>EnsureCreated()</c> by recording <see cref="InitialSqlServerMigrationId"/> in
    /// <c>[dbo].[__EFMigrationsHistory]</c> only when core tables already exist and the
    /// migration history table does not exist yet.
    /// </summary>
    public static string BuildLegacySqlServerBaselineSql(
        string migrationId = InitialSqlServerMigrationId,
        string productVersion = EfCoreProductVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(migrationId);
        ArgumentException.ThrowIfNullOrWhiteSpace(productVersion);

        var escapedMigrationId = migrationId.Replace("'", "''", StringComparison.Ordinal);
        var escapedProductVersion = productVersion.Replace("'", "''", StringComparison.Ordinal);

        return $"""
            IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NULL
               AND OBJECT_ID(N'[dbo].[Users]', N'U') IS NOT NULL
            BEGIN
                CREATE TABLE [dbo].[__EFMigrationsHistory] (
                    [MigrationId] nvarchar(150) NOT NULL,
                    [ProductVersion] nvarchar(32) NOT NULL,
                    CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
                );

                INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
                VALUES (N'{escapedMigrationId}', N'{escapedProductVersion}');
            END;
            """;
    }

    public static void Initialize(TutorMatchDbContext dbContext, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(dbContext);

        var strategy = dbContext.Database.CreateExecutionStrategy();
        strategy.Execute(() =>
        {
            if (dbContext.Database.IsSqlServer())
            {
                AdoptLegacySchemaIfNeeded(
                    () => IsLegacySqlServerSchema(dbContext),
                    sql => dbContext.Database.ExecuteSqlRaw(sql),
                    logger);
            }

            dbContext.Database.Migrate();
        });
    }

    public static bool AdoptLegacySchemaIfNeeded(
        Func<bool> isLegacySchemaDetector,
        Action<string> executeBaselineSql,
        ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(isLegacySchemaDetector);
        ArgumentNullException.ThrowIfNull(executeBaselineSql);

        if (!isLegacySchemaDetector())
        {
            return false;
        }

        logger?.LogWarning(
            "Legacy Azure SQL schema created without __EFMigrationsHistory detected. Recording baseline migration {MigrationId} before applying pending EF Core migrations.",
            InitialSqlServerMigrationId);

        executeBaselineSql(BuildLegacySqlServerBaselineSql());
        return true;
    }

    [ExcludeFromCodeCoverage]
    private static bool IsLegacySqlServerSchema(TutorMatchDbContext dbContext)
    {
        var connection = dbContext.Database.GetDbConnection();
        var shouldClose = connection.State != ConnectionState.Open;
        if (shouldClose)
        {
            connection.Open();
        }

        try
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT CASE
                    WHEN OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NULL
                     AND OBJECT_ID(N'[dbo].[Users]', N'U') IS NOT NULL
                    THEN 1 ELSE 0 END;
                """;

            var result = command.ExecuteScalar();
            return result is not null && Convert.ToInt32(result) == 1;
        }
        finally
        {
            if (shouldClose && connection.State == ConnectionState.Open)
            {
                connection.Close();
            }
        }
    }
}
