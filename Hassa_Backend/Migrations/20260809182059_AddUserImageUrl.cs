using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddUserImageUrl : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // This migration was introduced after some databases had already
            // received ImageUrl through the following payment-method migration.
            // Keep it idempotent so those databases can safely record this
            // migration without trying to add the column a second time.
            migrationBuilder.Sql(
                "ALTER TABLE \"AspNetUsers\" ADD COLUMN IF NOT EXISTS \"ImageUrl\" text;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "ALTER TABLE \"AspNetUsers\" DROP COLUMN IF EXISTS \"ImageUrl\";");
        }
    }
}
