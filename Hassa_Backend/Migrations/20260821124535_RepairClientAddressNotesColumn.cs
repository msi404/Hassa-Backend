using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    public partial class RepairClientAddressNotesColumn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The earlier AddClientAddressNotes migration updated its model snapshot but
            // contained no SQL, so fresh databases are missing the column EF expects.
            migrationBuilder.Sql(
                """
                ALTER TABLE "ClientAddresses"
                ADD COLUMN IF NOT EXISTS "Notes" text;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Do not drop this column on rollback: it belongs to the earlier
            // AddClientAddressNotes model change and may predate this repair migration.
        }
    }
}
