# Azure SQL Migrations & Azure Container Apps Operations Guide

Acest document descrie arhitectura de migrări EF Core pentru **Azure SQL** (remediere `MAJ-02`, issue #78), procedura de tranziție pentru bazele create anterior cu `EnsureCreated()` și verificările de producție pe **Azure Container Apps**.

---

## 1. Arhitectura migrațiilor pe două providere (SQLite vs Azure SQL)

TutorMatch folosește două providere relaționale:
- **SQLite** (dezvoltare locală și teste): `TutorMatchDbContext` → migrații în `TutorMatch/src/TutorMatch.Api/Infrastructure/Persistence/Migrations/`
- **SQL Server / Azure SQL** (producție): `SqlServerTutorMatchDbContext` (subclasă a `TutorMatchDbContext`) → migrații dedicate în `TutorMatch/src/TutorMatch.Api/Infrastructure/Persistence/SqlServerMigrations/`

Atunci când `Database__Provider=SqlServer`, `AddPersistence()` înregistrează `SqlServerTutorMatchDbContext` cu:
- `EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: 15s)` pentru cold-start-ul Azure SQL Serverless;
- `CommandTimeout(60)` pentru a preveni timeout-urile premature la trezirea bazei Serverless;
- forward DI `TutorMatchDbContext -> SqlServerTutorMatchDbContext`, astfel încât toate repository-urile și handler-ele primesc automat contextul SQL Server;
- validare explicită la pornire pentru `ConnectionStrings:DefaultConnection`.

La pornirea aplicației, `DatabaseInitializer.Initialize()` înlocuiește complet `EnsureCreated()` și aplică `dbContext.Database.Migrate()` în interiorul `CreateExecutionStrategy()`.

---

## 2. Tranziția unei baze Azure SQL existente (creată anterior cu `EnsureCreated()`)

O bază Azure SQL creată anterior cu `EnsureCreated()` are deja toate cele 9 tabele (`Users`, `Tutors`, `Students`, `Subjects`, `TutorSubjects`, `TutorAvailabilities`, `TutorEmbeddings`, `Sessions`, `Ratings`), dar **nu are tabelul `[dbo].[__EFMigrationsHistory]`**.

### Tranziție automată (zero-downtime)
La prima pornire a noii versiuni pe Azure Container Apps, `DatabaseInitializer.Initialize()` detectează automat cazul în care `[dbo].[Users]` există dar `[dbo].[__EFMigrationsHistory]` lipsește, creează `[dbo].[__EFMigrationsHistory]`, înregistrează migrația baseline `20261213143836_InitialSqlServerCreate`, și apoi rulează `dbContext.Database.Migrate()` pentru eventualele migrații viitoare.

### Tranziție / verificare manuală (opțional, recomandat pentru audit)
Poți rula oricând scriptul idempotent [scripts/azure-sql-baseline.sql](../scripts/azure-sql-baseline.sql) în **Azure Portal → SQL Database → Query Editor** pentru a verifica tabela `[dbo].[__EFMigrationsHistory]`.

---

## 3. Cum adaugi o migrație nouă pe viitor (pentru toată echipa)

Ori de câte ori modifici o entitate de domeniu sau o configurație EF Core, generează migrația pentru **ambele** providere din rădăcina repository-ului:

```bash
# 1. Migrație SQLite (local + teste)
dotnet ef migrations add <NumeMigratie> \
  --context TutorMatchDbContext \
  --output-dir Infrastructure/Persistence/Migrations \
  --project TutorMatch/src/TutorMatch.Api/TutorMatch.Api.csproj

# 2. Migrație SQL Server / Azure SQL (producție — nu necesită conexiune Azure live)
dotnet ef migrations add <NumeMigratie> \
  --context SqlServerTutorMatchDbContext \
  --output-dir Infrastructure/Persistence/SqlServerMigrations \
  --project TutorMatch/src/TutorMatch.Api/TutorMatch.Api.csproj
```

> **Important:** Adaugă `[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]` pe clasa migrației generate și pe `ModelSnapshot` pentru a nu distorsiona pragul de 80% code coverage din CI. Testele din `MigrationsTests.cs` verifică automat în CI că niciunul dintre cele două modele (SQLite și SQL Server) nu are modificări nemigrate (`HasPendingModelChanges() == false`).

---

## 4. Configurare recomandată în Azure Container Apps

Variabile de mediu / secrete necesare pe Container App (`tutormatch-app`):

| Variabilă | Tip | Exemplu / Notă |
|---|---|---|
| `Database__Provider` | Env var | `SqlServer` |
| `ConnectionStrings__DefaultConnection` | Secret | Connection string Azure SQL (`Encrypt=True;TrustServerCertificate=False;`) |
| `Jwt__SecretKey` | Secret | Minim 32 caractere random |
| `AllowedOrigins` | Env var | `https://<fqdn>.azurecontainerapps.io` (acceptă și listă separată prin virgulă sau `AllowedOrigins__0`) |
| `Google__ClientId` | Env var / Secret | Google OAuth Web Client ID — adaugă `https://<fqdn>.azurecontainerapps.io` în *Authorized JavaScript origins* din Google Cloud Console |

### Endpoint-uri de verificare sănătate
- **Liveness:** `GET /health` → `200 OK` (`{ "status": "healthy" }`)
- **Readiness (verifică și conexiunea Azure SQL):** `GET /health/ready` → `200 OK` (`{ "status": "ready", "provider": "Microsoft.EntityFrameworkCore.SqlServer" }`) sau `503 Service Unavailable`.
- Workflow-ul `.github/workflows/deploy.yml` verifică automat `/health/ready` după deploy (cu o fereastră de 120s pentru a acoperi trezirea Azure SQL Serverless + rularea migrațiilor).
