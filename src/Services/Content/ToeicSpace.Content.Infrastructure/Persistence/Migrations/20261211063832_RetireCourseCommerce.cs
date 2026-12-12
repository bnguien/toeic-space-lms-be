using Microsoft.EntityFrameworkCore.Migrations;

namespace ToeicSpace.Content.Infrastructure.Persistence.Migrations;

public partial class RetireCourseCommerce : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Preserve financial history outside the application's EF model.
        migrationBuilder.Sql("""
            CREATE TABLE LegacyCoursePrices (
                CourseId char(36) CHARACTER SET ascii COLLATE ascii_general_ci PRIMARY KEY,
                Price decimal(18,0) NOT NULL
            );
            """);
        migrationBuilder.Sql("INSERT INTO LegacyCoursePrices (CourseId, Price) SELECT Id, Price FROM Courses;");
        migrationBuilder.Sql("""
            RENAME TABLE CoursePromotions TO LegacyCoursePromotions,
                PromotionReservations TO LegacyPromotionReservations,
                CourseSlotReservations TO LegacyCourseSlotReservations;
            """);
        migrationBuilder.Sql("ALTER TABLE Courses DROP CHECK CK_Courses_Price_Nonnegative, DROP COLUMN Price;");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE Courses ADD COLUMN Price decimal(18,0) NOT NULL DEFAULT 0,
                ADD CONSTRAINT CK_Courses_Price_Nonnegative CHECK (Price >= 0);
            """);
        migrationBuilder.Sql("""
            UPDATE Courses c JOIN LegacyCoursePrices a ON c.Id = a.CourseId SET c.Price = a.Price;
            """);
        migrationBuilder.Sql("""
            RENAME TABLE LegacyCoursePromotions TO CoursePromotions,
                LegacyPromotionReservations TO PromotionReservations,
                LegacyCourseSlotReservations TO CourseSlotReservations;
            """);
        migrationBuilder.Sql("DROP TABLE LegacyCoursePrices;");
    }
}
