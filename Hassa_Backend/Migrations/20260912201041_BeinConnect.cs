using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

using Hassa_Backend.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(AppData))]
    [Migration("20260912201041_BeinConnect")]
    public partial class BeinConnect : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsSubscription",
                table: "Products",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql(
                """
                UPDATE "Products"
                SET "IsSubscription" = TRUE
                WHERE "ProductType" = 4
                   OR NULLIF(BTRIM("PremiumPlanId"), '') IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "IsSubscription",
                table: "Products");
        }
    }
}
