using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddCardIssuanceProvider : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Source",
                table: "CardIssuances",
                type: "integer",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.CreateIndex(
                name: "IX_CardIssuances_Source_BulkOrderId",
                table: "CardIssuances",
                columns: new[] { "Source", "BulkOrderId" },
                unique: true,
                filter: "\"Source\" = 1");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CardIssuances_Source_BulkOrderId",
                table: "CardIssuances");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "CardIssuances");
        }
    }
}
