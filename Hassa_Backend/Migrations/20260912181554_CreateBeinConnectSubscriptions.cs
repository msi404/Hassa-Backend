using System;
using Hassa_Backend.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(AppData))]
    [Migration("20260912181554_CreateBeinConnectSubscriptions")]
    public partial class CreateBeinConnectSubscriptions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "BeinConnectSubscriptions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProvinceId = table.Column<int>(type: "integer", nullable: false),
                    IsClaimed = table.Column<bool>(type: "boolean", nullable: false),
                    PhoneNumber = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    FirstName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    LastName = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderItemId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BeinConnectSubscriptions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BeinConnectSubscriptions_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BeinConnectSubscriptions_OrderItems_OrderItemId",
                        column: x => x.OrderItemId,
                        principalTable: "OrderItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BeinConnectSubscriptions_OrderItemId",
                table: "BeinConnectSubscriptions",
                column: "OrderItemId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_BeinConnectSubscriptions_UserId",
                table: "BeinConnectSubscriptions",
                column: "UserId");

            // Preserve already-fulfilled BeIN purchases when this table is introduced. Personal
            // details were not stored historically, so those fields remain empty until the owner
            // submits them through the PUT endpoint.
            migrationBuilder.Sql(
                """
                INSERT INTO "BeinConnectSubscriptions" (
                    "Id", "ProvinceId", "IsClaimed", "PhoneNumber", "FirstName", "LastName",
                    "UserId", "OrderItemId", "CreatedAt", "UpdatedAt", "IsDeleted")
                SELECT
                    md5(oi."Id"::text || ':bein-connect')::uuid,
                    1,
                    oi."BeinSubscriptionJson" IS NOT NULL,
                    '',
                    '',
                    '',
                    o."UserId",
                    oi."Id",
                    COALESCE(oi."CreatedAt", CURRENT_TIMESTAMP),
                    oi."UpdatedAt",
                    FALSE
                FROM "OrderItems" oi
                INNER JOIN "Orders" o ON o."Id" = oi."OrderId"
                INNER JOIN "Products" p ON p."Id" = oi."ProductId"
                WHERE p."ProductType" = 1
                  AND NULLIF(BTRIM(p."PremiumPlanId"), '') IS NOT NULL
                  AND oi."IsDeleted" = FALSE
                  AND (
                      SELECT COUNT(*)
                      FROM "CardIssuances" ci
                      WHERE ci."OrderItemId" = oi."Id"
                        AND ci."Status" = 1
                        AND ci."IsDeleted" = FALSE
                  ) >= oi."Quantity"
                ON CONFLICT ("OrderItemId") DO NOTHING;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BeinConnectSubscriptions");
        }
    }
}
