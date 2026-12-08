using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PrintFleet.WorkTracker.Api.Migrations
{
    /// <inheritdoc />
    public partial class ChangeNoteVerification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsChangeNote",
                table: "MonthlyTasks",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ReopenCount",
                table: "MonthlyTasks",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ReopenReason",
                table: "MonthlyTasks",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReopenedAt",
                table: "MonthlyTasks",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "VerifiedAt",
                table: "MonthlyTasks",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "VerifiedById",
                table: "MonthlyTasks",
                type: "uuid",
                nullable: true);

            // Change notes raised before this change: goals in a category that a closure KPI counts, created by someone
            // other than the plan's owner (a tester, team lead or the Admin raised them).
            migrationBuilder.Sql("""
                UPDATE "MonthlyTasks" AS t
                SET "IsChangeNote" = TRUE
                FROM "MonthlyWorkSheets" AS s
                WHERE t."MonthlyWorkSheetId" = s."Id"
                  AND t."CreatedBy" <> s."UserId"
                  AND t."WorkCategoryId" IN (
                      SELECT k."WorkCategoryId" FROM "KpiDefinitions" AS k
                      WHERE k."WorkCategoryId" IS NOT NULL AND k."Measure" IN ('ClosureRatio', 'ClosureDays'));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsChangeNote",
                table: "MonthlyTasks");

            migrationBuilder.DropColumn(
                name: "ReopenCount",
                table: "MonthlyTasks");

            migrationBuilder.DropColumn(
                name: "ReopenReason",
                table: "MonthlyTasks");

            migrationBuilder.DropColumn(
                name: "ReopenedAt",
                table: "MonthlyTasks");

            migrationBuilder.DropColumn(
                name: "VerifiedAt",
                table: "MonthlyTasks");

            migrationBuilder.DropColumn(
                name: "VerifiedById",
                table: "MonthlyTasks");
        }
    }
}
