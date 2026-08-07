using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    public partial class UpdateUser : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // This migration replaced an older migration with a different ID in some
            // databases. Those databases already have the column but not this history
            // entry, so keep the operation safe for both fresh and existing schemas.
            migrationBuilder.Sql(
                "ALTER TABLE \"AspNetUsers\" ADD COLUMN IF NOT EXISTS \"Gender\" integer NOT NULL DEFAULT 0;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "ALTER TABLE \"AspNetUsers\" DROP COLUMN IF EXISTS \"Gender\";");
        }
    }
}
