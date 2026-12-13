using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TutorMatch.Api.Infrastructure.Persistence;

/// <summary>
/// Enables <c>dotnet ef migrations</c> tooling to scaffold and inspect SQL Server / Azure SQL
/// migrations without requiring a live Azure SQL connection at design time.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class SqlServerTutorMatchDbContextFactory : IDesignTimeDbContextFactory<SqlServerTutorMatchDbContext>
{
    private const string DesignTimePlaceholderConnectionString =
        "Server=(localdb)\\mssqllocaldb;Database=TutorMatchDesignTime;Trusted_Connection=True;TrustServerCertificate=True;";

    public SqlServerTutorMatchDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection")
            ?? DesignTimePlaceholderConnectionString;

        var optionsBuilder = new DbContextOptionsBuilder<SqlServerTutorMatchDbContext>();
        optionsBuilder.UseSqlServer(connectionString, sqlOptions =>
        {
            sqlOptions.MigrationsAssembly(typeof(SqlServerTutorMatchDbContext).Assembly.FullName);
        });

        return new SqlServerTutorMatchDbContext(optionsBuilder.Options);
    }
}
