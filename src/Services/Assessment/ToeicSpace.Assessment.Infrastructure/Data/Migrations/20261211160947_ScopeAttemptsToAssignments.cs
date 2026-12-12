using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ToeicSpace.Assessment.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class ScopeAttemptsToAssignments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AssignmentId",
                table: "ToeicAttempts",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AlterColumn<Guid>(
                name: "ActiveTestId",
                table: "ToeicAttempts",
                type: "char(36)",
                nullable: true,
                computedColumnSql: "CASE WHEN `Status` = 'InProgress' AND `AssignmentId` IS NULL THEN `TestId` ELSE NULL END",
                stored: true,
                collation: "ascii_general_ci",
                oldClrType: typeof(Guid),
                oldType: "char(36)",
                oldNullable: true,
                oldComputedColumnSql: "CASE WHEN `Status` = 'InProgress' THEN `TestId` ELSE NULL END",
                oldStored: true)
                .OldAnnotation("Relational:Collation", "ascii_general_ci");

            migrationBuilder.AlterColumn<Guid>(
                name: "ActivePracticeSetId",
                table: "ToeicAttempts",
                type: "char(36)",
                nullable: true,
                computedColumnSql: "CASE WHEN `Status` = 'InProgress' AND `AssignmentId` IS NULL THEN `PracticeSetId` ELSE NULL END",
                stored: true,
                collation: "ascii_general_ci",
                oldClrType: typeof(Guid),
                oldType: "char(36)",
                oldNullable: true,
                oldComputedColumnSql: "CASE WHEN `Status` = 'InProgress' THEN `PracticeSetId` ELSE NULL END",
                oldStored: true)
                .OldAnnotation("Relational:Collation", "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "ActiveAssignmentId",
                table: "ToeicAttempts",
                type: "char(36)",
                nullable: true,
                computedColumnSql: "CASE WHEN `Status` = 'InProgress' THEN `AssignmentId` ELSE NULL END",
                stored: true,
                collation: "ascii_general_ci");

            migrationBuilder.CreateIndex(
                name: "IX_ToeicAttempts_UserId_ActiveAssignmentId",
                table: "ToeicAttempts",
                columns: new[] { "UserId", "ActiveAssignmentId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ToeicAttempts_UserId_AssignmentId",
                table: "ToeicAttempts",
                columns: new[] { "UserId", "AssignmentId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ToeicAttempts_UserId_ActiveAssignmentId",
                table: "ToeicAttempts");

            migrationBuilder.DropIndex(
                name: "IX_ToeicAttempts_UserId_AssignmentId",
                table: "ToeicAttempts");

            migrationBuilder.DropColumn(
                name: "ActiveAssignmentId",
                table: "ToeicAttempts");

            migrationBuilder.AlterColumn<Guid>(
                name: "ActiveTestId",
                table: "ToeicAttempts",
                type: "char(36)",
                nullable: true,
                computedColumnSql: "CASE WHEN `Status` = 'InProgress' THEN `TestId` ELSE NULL END",
                stored: true,
                collation: "ascii_general_ci",
                oldClrType: typeof(Guid),
                oldType: "char(36)",
                oldNullable: true,
                oldComputedColumnSql: "CASE WHEN `Status` = 'InProgress' AND `AssignmentId` IS NULL THEN `TestId` ELSE NULL END",
                oldStored: true)
                .OldAnnotation("Relational:Collation", "ascii_general_ci");

            migrationBuilder.AlterColumn<Guid>(
                name: "ActivePracticeSetId",
                table: "ToeicAttempts",
                type: "char(36)",
                nullable: true,
                computedColumnSql: "CASE WHEN `Status` = 'InProgress' THEN `PracticeSetId` ELSE NULL END",
                stored: true,
                collation: "ascii_general_ci",
                oldClrType: typeof(Guid),
                oldType: "char(36)",
                oldNullable: true,
                oldComputedColumnSql: "CASE WHEN `Status` = 'InProgress' AND `AssignmentId` IS NULL THEN `PracticeSetId` ELSE NULL END",
                oldStored: true)
                .OldAnnotation("Relational:Collation", "ascii_general_ci");

            migrationBuilder.DropColumn(
                name: "AssignmentId",
                table: "ToeicAttempts");
        }
    }
}
