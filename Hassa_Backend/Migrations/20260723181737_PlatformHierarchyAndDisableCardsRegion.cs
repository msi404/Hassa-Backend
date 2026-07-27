using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    public partial class PlatformHierarchyAndDisableCardsRegion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "CardsRegionId",
                table: "Products",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "Color1",
                table: "Platforms",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Color2",
                table: "Platforms",
                type: "character varying(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PlatformApiId",
                table: "Platforms",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "PlatformParantId",
                table: "Platforms",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Platforms_PlatformApiId",
                table: "Platforms",
                column: "PlatformApiId");

            migrationBuilder.CreateIndex(
                name: "IX_Platforms_PlatformParantId",
                table: "Platforms",
                column: "PlatformParantId");

            migrationBuilder.AddForeignKey(
                name: "FK_Platforms_Platforms_PlatformParantId",
                table: "Platforms",
                column: "PlatformParantId",
                principalTable: "Platforms",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Platforms_Platforms_PlatformParantId",
                table: "Platforms");

            migrationBuilder.DropIndex(
                name: "IX_Platforms_PlatformApiId",
                table: "Platforms");

            migrationBuilder.DropIndex(
                name: "IX_Platforms_PlatformParantId",
                table: "Platforms");

            migrationBuilder.DropColumn(
                name: "Color1",
                table: "Platforms");

            migrationBuilder.DropColumn(
                name: "Color2",
                table: "Platforms");

            migrationBuilder.DropColumn(
                name: "PlatformApiId",
                table: "Platforms");

            migrationBuilder.DropColumn(
                name: "PlatformParantId",
                table: "Platforms");

            migrationBuilder.AlterColumn<Guid>(
                name: "CardsRegionId",
                table: "Products",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
