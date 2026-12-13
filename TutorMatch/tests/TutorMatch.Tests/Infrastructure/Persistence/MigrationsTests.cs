using FluentAssertions;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TutorMatch.Api.Infrastructure;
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

    [Fact]
    public void Given_EmptySqliteDatabase_When_DatabaseInitializerRuns_Then_AppliesMigrationsCleanly()
    {
        using var migratedConnection = OpenConnection();
        using var createdConnection = OpenConnection();
        using (var migrated = CreateContext(migratedConnection)) DatabaseInitializer.Initialize(migrated);
        using (var created = CreateContext(createdConnection)) created.Database.EnsureCreated();

        ReadColumns(migratedConnection).Should().BeEquivalentTo(ReadColumns(createdConnection));
    }

    [Fact]
    public void Given_SqlServerModel_When_ComparedToSqlServerSnapshot_Then_HasNoPendingChanges()
    {
        using var dbContext = CreateSqlServerContext();

        dbContext.Database.HasPendingModelChanges().Should().BeFalse();
    }

    [Fact]
    public void Given_SqlServerAndSqliteContexts_When_ListingMigrations_Then_EachProviderOwnsIsolatedMigrationChain()
    {
        using var connection = OpenConnection();
        using var sqliteContext = CreateContext(connection);
        using var sqlServerContext = CreateSqlServerContext();

        var sqliteMigrations = sqliteContext.Database.GetMigrations().ToList();
        var sqlServerMigrations = sqlServerContext.Database.GetMigrations().ToList();

        sqlServerMigrations.Should().Contain(DatabaseInitializer.InitialSqlServerMigrationId);
        sqlServerMigrations.Should().NotContain(m => m.EndsWith("InitialCreate", StringComparison.Ordinal));

        sqliteMigrations.Should().Contain(m => m.EndsWith("InitialCreate", StringComparison.Ordinal));
        sqliteMigrations.Should().NotContain(DatabaseInitializer.InitialSqlServerMigrationId);
    }

    [Fact]
    public void Given_SqlServerMigrations_When_GeneratingMigrationScript_Then_ProducesValidSqlServerDdlWithoutSqliteArtifacts()
    {
        using var sqlServerContext = CreateSqlServerContext();
        var migrator = sqlServerContext.GetService<IMigrator>();

        var script = migrator.GenerateScript();

        script.Should().Contain("CREATE TABLE [Users]");
        script.Should().Contain("CREATE TABLE [RefreshTokens]");
        script.Should().Contain("CREATE TABLE [Tutors]");
        script.Should().Contain("CREATE TABLE [Sessions]");
        script.Should().Contain("CREATE TABLE [Subjects]");
        script.Should().Contain("CREATE TABLE [TutorEmbeddings]");
        script.Should().Contain("CREATE TABLE [Ratings]");
        script.Should().Contain("uniqueidentifier");
        script.Should().Contain("nvarchar(200)");
        script.Should().Contain("decimal(18,2)");
        script.Should().Contain("varbinary(max)");
        script.Should().Contain("datetime2");
        script.Should().Contain(DatabaseInitializer.InitialSqlServerMigrationId);
        script.Should().NotContain("NOCASE");
        script.Should().NotContain("BLOB");
    }

    [Fact]
    public void Given_LegacySqlServerSchemaDetected_When_AdoptLegacySchemaRuns_Then_ExecutesIdempotentBaselineSql()
    {
        string? executedSql = null;

        var adopted = DatabaseInitializer.AdoptLegacySchemaIfNeeded(
            () => true,
            sql => executedSql = sql);

        adopted.Should().BeTrue();
        executedSql.Should().NotBeNull();
        executedSql.Should().Contain("OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NULL");
        executedSql.Should().Contain("OBJECT_ID(N'[dbo].[Users]', N'U') IS NOT NULL");
        executedSql.Should().Contain(DatabaseInitializer.InitialSqlServerMigrationId);
        executedSql.Should().Contain(DatabaseInitializer.EfCoreProductVersion);
    }

    [Fact]
    public void Given_FreshOrAlreadyMigratedSchema_When_AdoptLegacySchemaRuns_Then_DoesNotExecuteBaselineSql()
    {
        var executed = false;

        var adopted = DatabaseInitializer.AdoptLegacySchemaIfNeeded(
            () => false,
            _ => executed = true);

        adopted.Should().BeFalse();
        executed.Should().BeFalse();
    }

    [Fact]
    public void Given_SqlServerProviderConfig_When_AddPersistenceCalled_Then_ResolvesSqlServerTutorMatchDbContext()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = "SqlServer",
                ["ConnectionStrings:DefaultConnection"] =
                    "Server=tcp:example.database.windows.net,1433;Initial Catalog=TutorMatch;User ID=test;Password=test;"
            })
            .Build();

        var services = new ServiceCollection();
        services.AddPersistence(config);

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<TutorMatchDbContext>();

        dbContext.Should().BeOfType<SqlServerTutorMatchDbContext>();
        dbContext.Database.IsSqlServer().Should().BeTrue();
    }

    [Fact]
    public void Given_SqlServerProviderWithoutConnectionString_When_AddPersistenceCalled_Then_ThrowsInvalidOperationException()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Database:Provider"] = "SqlServer"
            })
            .Build();

        var services = new ServiceCollection();

        Action act = () => services.AddPersistence(config);

        act.Should().Throw<InvalidOperationException>()
            .WithMessage("*ConnectionStrings:DefaultConnection*");
    }

    private static SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();
        return connection;
    }

    private static TutorMatchDbContext CreateContext(SqliteConnection connection) =>
        new(new DbContextOptionsBuilder<TutorMatchDbContext>().UseSqlite(connection).Options);

    private static SqlServerTutorMatchDbContext CreateSqlServerContext() =>
        new(new DbContextOptionsBuilder<SqlServerTutorMatchDbContext>()
            .UseSqlServer(
                "Server=(localdb)\\mssqllocaldb;Database=TutorMatchTests;Trusted_Connection=True;",
                sql => sql.MigrationsAssembly(typeof(SqlServerTutorMatchDbContext).Assembly.FullName))
            .Options);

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
