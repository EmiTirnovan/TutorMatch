-- =============================================================================
-- TutorMatch - Azure SQL One-Time Baseline Transition Script (Issue #78 / MAJ-02)
-- =============================================================================
-- Scop:
--   Alineaza o baza Azure SQL existenta (creata anterior cu EnsureCreated()) la
--   sistemul oficial de migrari EF Core (SqlServerMigrations) fara pierdere de date.
--
-- Nota:
--   Scriptul este 100% IDEMPOTENT si este aplicat si automat la pornire de catre
--   DatabaseInitializer.Initialize(), dar poate fi rulat si verificat manual in
--   Azure Portal -> SQL Database -> Query Editor inainte sau dupa deploy.
-- =============================================================================

IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NULL
   AND OBJECT_ID(N'[dbo].[Users]', N'U') IS NOT NULL
BEGIN
    CREATE TABLE [dbo].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );

    INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261213143836_InitialSqlServerCreate', N'11.0.0');

    PRINT 'Baseline migration 20261213143836_InitialSqlServerCreate recorded successfully.';
END
ELSE
BEGIN
    PRINT 'No baseline action required (__EFMigrationsHistory already exists or database is empty).';
END;
GO

-- Verificare stare migrari:
SELECT [MigrationId], [ProductVersion]
FROM [dbo].[__EFMigrationsHistory]
ORDER BY [MigrationId];
GO
