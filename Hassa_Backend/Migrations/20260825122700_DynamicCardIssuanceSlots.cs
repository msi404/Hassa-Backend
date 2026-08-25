using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    public partial class DynamicCardIssuanceSlots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CardIssuances_OrderItemId",
                table: "CardIssuances");

            migrationBuilder.AddColumn<int>(
                name: "UnitIndex",
                table: "CardIssuances",
                type: "integer",
                nullable: true);

            // Preserve historical purchases while assigning each existing issuance a stable
            // per-item slot. Rows beyond the purchased quantity remain available for operational
            // reconciliation, but customer APIs exclude those excess slots.
            migrationBuilder.Sql(
                """
                WITH ranked AS (
                    SELECT
                        "Id",
                        (ROW_NUMBER() OVER (
                            PARTITION BY "OrderItemId"
                            ORDER BY "CreatedAt" NULLS LAST, "Id") - 1)::integer AS "UnitIndex"
                    FROM "CardIssuances"
                )
                UPDATE "CardIssuances" AS issuance
                SET "UnitIndex" = ranked."UnitIndex"
                FROM ranked
                WHERE issuance."Id" = ranked."Id";
                """);

            migrationBuilder.AlterColumn<int>(
                name: "UnitIndex",
                table: "CardIssuances",
                type: "integer",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "integer",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_CardIssuances_OrderItemId_UnitIndex",
                table: "CardIssuances",
                columns: new[] { "OrderItemId", "UnitIndex" },
                unique: true,
                filter: "NOT \"IsDeleted\"");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_CardIssuances_OrderItemId_UnitIndex",
                table: "CardIssuances");

            migrationBuilder.DropColumn(
                name: "UnitIndex",
                table: "CardIssuances");

            migrationBuilder.CreateIndex(
                name: "IX_CardIssuances_OrderItemId",
                table: "CardIssuances",
                column: "OrderItemId");
        }
    }
}
