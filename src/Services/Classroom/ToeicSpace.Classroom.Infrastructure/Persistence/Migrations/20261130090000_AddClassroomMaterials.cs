using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ToeicSpace.Classroom.Infrastructure.Persistence.Migrations;

public partial class AddClassroomMaterials : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "ClassroomMaterials",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                ClassId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                ClassSessionId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                CreatedBy = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                Title = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                Description = table.Column<string>(type: "varchar(2000)", maxLength: 2000, nullable: true)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                Kind = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                ObjectKey = table.Column<string>(type: "varchar(512)", maxLength: 512, nullable: true)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                ExternalUrl = table.Column<string>(type: "varchar(2048)", maxLength: 2048, nullable: true)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                FileName = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                ContentType = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: true)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                SizeBytes = table.Column<long>(type: "bigint", nullable: true),
                Status = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false)
                    .Annotation("MySql:CharSet", "utf8mb4"),
                CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ClassroomMaterials", x => x.Id);
                table.ForeignKey("FK_ClassroomMaterials_Classes_ClassId", x => x.ClassId, "Classes", "Id", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_ClassroomMaterials_ClassSessions_ClassSessionId", x => x.ClassSessionId, "ClassSessions", "Id", onDelete: ReferentialAction.Restrict);
            })
            .Annotation("MySql:CharSet", "utf8mb4");

        migrationBuilder.CreateIndex("IX_ClassroomMaterials_ClassId_Status_CreatedAt", "ClassroomMaterials", new[] { "ClassId", "Status", "CreatedAt" });
        migrationBuilder.CreateIndex("IX_ClassroomMaterials_ClassSessionId_Status", "ClassroomMaterials", new[] { "ClassSessionId", "Status" });
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable("ClassroomMaterials");
}
