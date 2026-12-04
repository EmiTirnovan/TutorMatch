using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TutorMatch.Api.Infrastructure.Persistence;
using Xunit;

namespace TutorMatch.Tests.Infrastructure.Persistence;

public class MigrationsTests
{
    [Fact]
    public void Given_CurrentModel_When_ComparedToMigrationSnapshot_Then_HasNoPendingChanges()
    {
        using var connection = OpenConnection();
        using var dbContext = CreateContext(connection);

        dbContext.Database.HasPendingModelChanges().Should().BeFalse();
    }

    [Fact]
    public void Given_EmptyDatabase_When_Migrated_Then_SchemaMatchesModel()
    {
        using var migratedConnection = OpenConnection();
        using var createdConnection = OpenConnection();
        using (var migrated = CreateContext(migratedConnection)) migrated.Database.Migrate();
        using (var created = CreateContext(createdConnection)) created.Database.EnsureCreated();

        ReadColumns(migratedConnection).Should().BeEquivalentTo(ReadColumns(createdConnection));
    }

    private static SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        return connection;
    }

    private static TutorMatchDbContext CreateContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<TutorMatchDbContext>().UseSqlite(connection).Options);

    private static List<string> ReadColumns(SqliteConnection connection)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT m.name || '.' || c.name || ':' || c.type || ':' || c."notnull"
            FROM sqlite_master m JOIN pragma_table_info(m.name) c
            WHERE m.type = 'table' AND m.name NOT LIKE 'sqlite_%' AND m.name NOT IN ('__EFMigrationsHistory', '__EFMigrationsLock')
            """;
        using var reader = command.ExecuteReader();
        var columns = new List<string>();
        while (reader.Read()) columns.Add(reader.GetString(0));
        return columns;
    }
}
