using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddSavePaymentMethodIntent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "SavePaymentMethodRequested",
                table: "Payments",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "SavePaymentMethodRequested",
                table: "Payments");
        }
    }
}
