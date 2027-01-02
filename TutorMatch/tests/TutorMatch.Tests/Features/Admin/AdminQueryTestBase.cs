using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Infrastructure.Persistence;

namespace TutorMatch.Tests.Features.Admin;

// Shared SQLite in-memory database setup for the admin query handler tests.
public abstract class AdminQueryTestBase : IDisposable
{
    private readonly SqliteConnection _connection;
    protected TutorMatchDbContext Context { get; }

    protected AdminQueryTestBase()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<TutorMatchDbContext>()
            .UseSqlite(_connection)
            .Options;

        Context = new TutorMatchDbContext(options);
        Context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        Context.Dispose();
        _connection.Dispose();
        GC.SuppressFinalize(this);
    }
}
