using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    public partial class RefineNojoomCardFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "CardSerial",
                table: "OrderItems",
                newName: "ReceivedDate");

            migrationBuilder.RenameColumn(
                name: "CardData",
                table: "OrderItems",
                newName: "ProductionType");

            migrationBuilder.AddColumn<int>(
                name: "CardId",
                table: "OrderItems",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CardStatus",
                table: "OrderItems",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CardId",
                table: "OrderItems");

            migrationBuilder.DropColumn(
                name: "CardStatus",
                table: "OrderItems");

            migrationBuilder.RenameColumn(
                name: "ReceivedDate",
                table: "OrderItems",
                newName: "CardSerial");

            migrationBuilder.RenameColumn(
                name: "ProductionType",
                table: "OrderItems",
                newName: "CardData");
        }
    }
}
