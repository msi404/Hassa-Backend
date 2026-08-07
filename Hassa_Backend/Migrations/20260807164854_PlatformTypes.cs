using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    public partial class PlatformTypes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "PlatformTypeId",
                table: "Platforms",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PlatformTypes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "text", nullable: false),
                    NameEn = table.Column<string>(type: "text", nullable: false),
                    ImagePath = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PlatformTypes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Platforms_PlatformTypeId",
                table: "Platforms",
                column: "PlatformTypeId");

            migrationBuilder.AddForeignKey(
                name: "FK_Platforms_PlatformTypes_PlatformTypeId",
                table: "Platforms",
                column: "PlatformTypeId",
                principalTable: "PlatformTypes",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Platforms_PlatformTypes_PlatformTypeId",
                table: "Platforms");

            migrationBuilder.DropTable(
                name: "PlatformTypes");

            migrationBuilder.DropIndex(
                name: "IX_Platforms_PlatformTypeId",
                table: "Platforms");

            migrationBuilder.DropColumn(
                name: "PlatformTypeId",
                table: "Platforms");
        }
    }
}
