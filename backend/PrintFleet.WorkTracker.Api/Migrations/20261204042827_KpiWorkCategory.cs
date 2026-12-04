using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PrintFleet.WorkTracker.Api.Migrations
{
    /// <inheritdoc />
    public partial class KpiWorkCategory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "WorkCategoryId",
                table: "KpiDefinitions",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_KpiDefinitions_WorkCategoryId",
                table: "KpiDefinitions",
                column: "WorkCategoryId");

            migrationBuilder.AddForeignKey(
                name: "FK_KpiDefinitions_WorkCategories_WorkCategoryId",
                table: "KpiDefinitions",
                column: "WorkCategoryId",
                principalTable: "WorkCategories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_KpiDefinitions_WorkCategories_WorkCategoryId",
                table: "KpiDefinitions");

            migrationBuilder.DropIndex(
                name: "IX_KpiDefinitions_WorkCategoryId",
                table: "KpiDefinitions");

            migrationBuilder.DropColumn(
                name: "WorkCategoryId",
                table: "KpiDefinitions");
        }
    }
}
