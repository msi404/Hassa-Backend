using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddPromotionScope : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "Active",
                table: "Promotions",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "EndAt",
                table: "Promotions",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(2100, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.AddColumn<DateTime>(
                name: "StartAt",
                table: "Promotions",
                type: "timestamp with time zone",
                nullable: false,
                defaultValue: new DateTime(2000, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc));

            migrationBuilder.AddColumn<int>(
                name: "TotalUsage",
                table: "Promotions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TotalUsagePerUser",
                table: "Promotions",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "PromotionDiscountAmount",
                table: "Orders",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "PromotionContexts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PromotionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Context = table.Column<int>(type: "integer", nullable: false),
                    ContextIds = table.Column<Guid[]>(type: "uuid[]", nullable: false),
                    PhoneNumbers = table.Column<string[]>(type: "text[]", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PromotionContexts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PromotionContexts_Promotions_PromotionId",
                        column: x => x.PromotionId,
                        principalTable: "Promotions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PromotionContexts_ContextIds",
                table: "PromotionContexts",
                column: "ContextIds")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "IX_PromotionContexts_PhoneNumbers",
                table: "PromotionContexts",
                column: "PhoneNumbers")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "IX_PromotionContexts_PromotionId",
                table: "PromotionContexts",
                column: "PromotionId",
                unique: true);

            // Preserve existing promotions as active, unrestricted product-scoped codes.
            migrationBuilder.Sql(
                """
                INSERT INTO "PromotionContexts"
                    ("Id", "PromotionId", "Context", "ContextIds", "PhoneNumbers", "CreatedAt", "IsDeleted")
                SELECT gen_random_uuid(), "Id", 0, ARRAY[]::uuid[], ARRAY[]::text[], NOW(), FALSE
                FROM "Promotions";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PromotionContexts");

            migrationBuilder.DropColumn(
                name: "Active",
                table: "Promotions");

            migrationBuilder.DropColumn(
                name: "EndAt",
                table: "Promotions");

            migrationBuilder.DropColumn(
                name: "StartAt",
                table: "Promotions");

            migrationBuilder.DropColumn(
                name: "TotalUsage",
                table: "Promotions");

            migrationBuilder.DropColumn(
                name: "TotalUsagePerUser",
                table: "Promotions");

            migrationBuilder.DropColumn(
                name: "PromotionDiscountAmount",
                table: "Orders");
        }
    }
}
