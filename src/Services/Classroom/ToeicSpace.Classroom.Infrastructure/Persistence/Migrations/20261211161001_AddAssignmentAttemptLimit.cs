using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAssignmentAttemptLimit : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MaxAttempts",
                table: "ClassAssignments",
                type: "int",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_ClassAssignment_MaxAttempts",
                table: "ClassAssignments",
                sql: "`MaxAttempts` IS NULL OR `MaxAttempts` > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_ClassAssignment_MaxAttempts",
                table: "ClassAssignments");

            migrationBuilder.DropColumn(
                name: "MaxAttempts",
                table: "ClassAssignments");
        }
    }
}
