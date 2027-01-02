using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TutorMatch.Api.Infrastructure.Persistence.SqlServerMigrations;

/// <inheritdoc />
[System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
public partial class _20270102111242_AddSqlServerUserSuspensionAndTutorReports : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "IsSuspended",
            table: "Users",
            type: "bit",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<DateTime>(
            name: "SuspendedAt",
            table: "Users",
            type: "datetime2",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "SuspendedReason",
            table: "Users",
            type: "nvarchar(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.CreateTable(
            name: "TutorReports",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                TutorId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                ReporterUserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SessionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                Reason = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                Status = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                AdminNotes = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                ReviewedByAdminId = table.Column<Guid>(type: "uniqueidentifier", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TutorReports", x => x.Id);
                table.ForeignKey(
                    name: "FK_TutorReports_Sessions_SessionId",
                    column: x => x.SessionId,
                    principalTable: "Sessions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "FK_TutorReports_Tutors_TutorId",
                    column: x => x.TutorId,
                    principalTable: "Tutors",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_TutorReports_Users_ReporterUserId",
                    column: x => x.ReporterUserId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_TutorReports_Users_ReviewedByAdminId",
                    column: x => x.ReviewedByAdminId,
                    principalTable: "Users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Users_IsSuspended",
            table: "Users",
            column: "IsSuspended");

        migrationBuilder.CreateIndex(
            name: "IX_TutorReports_ReporterUserId_TutorId",
            table: "TutorReports",
            columns: new[] { "ReporterUserId", "TutorId" });

        migrationBuilder.CreateIndex(
            name: "IX_TutorReports_ReviewedByAdminId",
            table: "TutorReports",
            column: "ReviewedByAdminId");

        migrationBuilder.CreateIndex(
            name: "IX_TutorReports_SessionId",
            table: "TutorReports",
            column: "SessionId");

        migrationBuilder.CreateIndex(
            name: "IX_TutorReports_Status",
            table: "TutorReports",
            column: "Status");

        migrationBuilder.CreateIndex(
            name: "IX_TutorReports_TutorId",
            table: "TutorReports",
            column: "TutorId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "TutorReports");

        migrationBuilder.DropIndex(
            name: "IX_Users_IsSuspended",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "IsSuspended",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "SuspendedAt",
            table: "Users");

        migrationBuilder.DropColumn(
            name: "SuspendedReason",
            table: "Users");
    }
}
