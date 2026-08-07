using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    public partial class ConfigurePlatformTypeCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Platforms_PlatformTypes_PlatformTypeId",
                table: "Platforms");

            migrationBuilder.AlterColumn<string>(
                name: "NameEn",
                table: "PlatformTypes",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "PlatformTypes",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "ImagePath",
                table: "PlatformTypes",
                type: "character varying(512)",
                maxLength: 512,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.CreateIndex(
                name: "IX_PlatformTypes_NameEn",
                table: "PlatformTypes",
                column: "NameEn");

            migrationBuilder.AddForeignKey(
                name: "FK_Platforms_PlatformTypes_PlatformTypeId",
                table: "Platforms",
                column: "PlatformTypeId",
                principalTable: "PlatformTypes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Platforms_PlatformTypes_PlatformTypeId",
                table: "Platforms");

            migrationBuilder.DropIndex(
                name: "IX_PlatformTypes_NameEn",
                table: "PlatformTypes");

            migrationBuilder.AlterColumn<string>(
                name: "NameEn",
                table: "PlatformTypes",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "PlatformTypes",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200);

            migrationBuilder.AlterColumn<string>(
                name: "ImagePath",
                table: "PlatformTypes",
                type: "text",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "character varying(512)",
                oldMaxLength: 512);

            migrationBuilder.AddForeignKey(
                name: "FK_Platforms_PlatformTypes_PlatformTypeId",
                table: "Platforms",
                column: "PlatformTypeId",
                principalTable: "PlatformTypes",
                principalColumn: "Id");
        }
    }
}
