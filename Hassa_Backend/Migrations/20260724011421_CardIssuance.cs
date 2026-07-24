using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    public partial class CardIssuance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CardIssuances",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    ApiProductId = table.Column<int>(type: "integer", nullable: false),
                    BulkOrderId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ReferenceId = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    EncryptedSerial = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    SerialCode = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    ValidTo = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CardIssuances", x => x.Id);
                    table.ForeignKey(
                        name: "FK_CardIssuances_OrderItems_OrderItemId",
                        column: x => x.OrderItemId,
                        principalTable: "OrderItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_CardIssuances_BulkOrderId",
                table: "CardIssuances",
                column: "BulkOrderId");

            migrationBuilder.CreateIndex(
                name: "IX_CardIssuances_OrderId",
                table: "CardIssuances",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_CardIssuances_OrderItemId",
                table: "CardIssuances",
                column: "OrderItemId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CardIssuances");
        }
    }
}
