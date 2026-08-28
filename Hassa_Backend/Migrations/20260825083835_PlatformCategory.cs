using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    public partial class PlatformCategory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Some existing environments received this column before the migration-history row
            // was recorded. Keep the migration safe for both clean and drifted databases.
            migrationBuilder.Sql(
                """
                ALTER TABLE "Platforms"
                ADD COLUMN IF NOT EXISTS "PlatformCategory" integer;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                ALTER TABLE "Platforms"
                DROP COLUMN IF EXISTS "PlatformCategory";
                """);
        }
    }
}
