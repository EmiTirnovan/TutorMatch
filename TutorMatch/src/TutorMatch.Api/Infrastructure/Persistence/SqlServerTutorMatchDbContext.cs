using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;

namespace TutorMatch.Api.Infrastructure.Persistence;

/// <summary>
/// SQL Server / Azure SQL specialization of <see cref="TutorMatchDbContext"/> that owns
/// a dedicated provider-specific EF Core migration chain under <c>SqlServerMigrations</c>,
/// keeping SQLite local/test migrations isolated from Azure SQL production migrations.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class SqlServerTutorMatchDbContext : TutorMatchDbContext
{
    public SqlServerTutorMatchDbContext(DbContextOptions<SqlServerTutorMatchDbContext> options)
        : base(options)
    {
    }
}
