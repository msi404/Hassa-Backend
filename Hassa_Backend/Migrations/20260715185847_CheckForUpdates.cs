using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    public partial class CheckForUpdates : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DO $$
BEGIN
    IF EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'AspNetUsers' AND column_name = 'isOTPActivated'
    ) THEN
        ALTER TABLE ""AspNetUsers"" RENAME COLUMN ""isOTPActivated"" TO ""IsOTPActivated"";
    END IF;
END $$;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DO $$
BEGIN
    IF EXISTS (
        SELECT 1 FROM information_schema.columns
        WHERE table_name = 'AspNetUsers' AND column_name = 'IsOTPActivated'
    ) THEN
        ALTER TABLE ""AspNetUsers"" RENAME COLUMN ""IsOTPActivated"" TO ""isOTPActivated"";
    END IF;
END $$;");
        }
    }
}
