using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Domain.Reports;
using TutorMatch.Api.Domain.Sessions;
using TutorMatch.Api.Domain.Students;
using TutorMatch.Api.Domain.Tutors;
using TutorMatch.Api.Domain.Users;

namespace TutorMatch.Api.Infrastructure.Persistence;

// Entity Framework Core persistence setup is infrastructure code and is excluded from unit-test coverage.
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public class TutorMatchDbContext : DbContext
{
    public TutorMatchDbContext(DbContextOptions<TutorMatchDbContext> options)
        : base(options)
    {
    }

    protected TutorMatchDbContext(DbContextOptions options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Tutor> Tutors => Set<Tutor>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<Subject> Subjects => Set<Subject>();
    public DbSet<TutorSubject> TutorSubjects => Set<TutorSubject>();
    public DbSet<TutorEmbedding> TutorEmbeddings => Set<TutorEmbedding>();
    public DbSet<Rating> Ratings => Set<Rating>();
    public DbSet<TutorReport> TutorReports => Set<TutorReport>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Automatically discover and apply all IEntityTypeConfiguration implementations
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TutorMatchDbContext).Assembly);

        // Apply SQLite-only NOCASE collation only when targeting SQLite (SQL Server uses CI collation by default)
        if (Database.IsSqlite())
        {
            modelBuilder.Entity<Subject>()
                .Property(s => s.Name)
                .UseCollation("NOCASE");
        }
    }
}
