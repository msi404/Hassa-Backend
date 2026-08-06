using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    public partial class IntegrateBoxyDelivery : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Provinces",
                type: "character varying(8)",
                maxLength: 8,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "DeliveryAddressId",
                table: "Orders",
                type: "uuid",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE "Provinces" AS province
                SET "Code" = 'BGD'
                WHERE EXISTS (
                    SELECT 1 FROM "Regions" AS region
                    WHERE region."ProvinceId" = province."Id" AND region."Code" LIKE 'BG-%');

                UPDATE "Provinces" AS province
                SET "Code" = 'BAS'
                WHERE EXISTS (
                    SELECT 1 FROM "Regions" AS region
                    WHERE region."ProvinceId" = province."Id" AND region."Code" LIKE 'BS-%');

                UPDATE "Provinces" AS province
                SET "Code" = 'ARB'
                WHERE EXISTS (
                    SELECT 1 FROM "Regions" AS region
                    WHERE region."ProvinceId" = province."Id" AND region."Code" LIKE 'ER-%');
                """);

            migrationBuilder.CreateIndex(
                name: "IX_Orders_DeliveryAddressId",
                table: "Orders",
                column: "DeliveryAddressId");

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_ClientAddresses_DeliveryAddressId",
                table: "Orders",
                column: "DeliveryAddressId",
                principalTable: "ClientAddresses",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Orders_ClientAddresses_DeliveryAddressId",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_DeliveryAddressId",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Provinces");

            migrationBuilder.DropColumn(
                name: "DeliveryAddressId",
                table: "Orders");
        }
    }
}
