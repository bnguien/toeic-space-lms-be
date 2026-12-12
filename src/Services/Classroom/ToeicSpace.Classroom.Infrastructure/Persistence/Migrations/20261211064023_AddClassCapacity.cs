using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddClassCapacity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MaxStudents",
                table: "Classes",
                type: "int",
                nullable: false,
                defaultValue: 30);

            migrationBuilder.Sql("""
                UPDATE Classes c
                JOIN (SELECT ClassId, COUNT(*) AS CurrentCount FROM ClassEnrollments
                      WHERE Status = 'Active' AND WithdrawnAt IS NULL GROUP BY ClassId) e
                    ON e.ClassId = c.Id
                SET c.MaxStudents = GREATEST(c.MaxStudents, e.CurrentCount);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MaxStudents",
                table: "Classes");
        }
    }
}
