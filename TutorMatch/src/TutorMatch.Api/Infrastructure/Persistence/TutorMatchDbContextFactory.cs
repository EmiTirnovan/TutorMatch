using System.Diagnostics.CodeAnalysis;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TutorMatch.Api.Infrastructure.Persistence;

/// <summary>
/// Enables <c>dotnet ef migrations</c> tooling to scaffold SQLite migrations explicitly for
/// <see cref="TutorMatchDbContext"/> without matching <see cref="SqlServerTutorMatchDbContextFactory"/>.
/// </summary>
[ExcludeFromCodeCoverage]
public sealed class TutorMatchDbContextFactory : IDesignTimeDbContextFactory<TutorMatchDbContext>
{
    public TutorMatchDbContext CreateDbContext(string[] args)
    {
        var optionsBuilder = new DbContextOptionsBuilder<TutorMatchDbContext>();
        optionsBuilder.UseSqlite("Data Source=tutormatch.db");
        return new TutorMatchDbContext(optionsBuilder.Options);
    }
}
