using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    public partial class ConsolidateUserPaymentMethodFlow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "FailureReason",
                table: "UserPaymentMethods",
                type: "character varying(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "UserPaymentMethods",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "TokenFingerprint",
                table: "UserPaymentMethods",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            // Preserve unfinished setup attempts in the table that now owns the complete lifecycle.
            // Successful attempts already have a UserPaymentMethods row; if one is missing, retain
            // it as Pending so verify/reconciliation can safely fetch the token again. RawResponse
            // is deliberately not copied because provider responses may contain a plaintext token.
            migrationBuilder.Sql(
                """
                INSERT INTO "UserPaymentMethods"
                    ("Id", "UserId", "PaymentType", "Provider", "LastFour", "CardBrand",
                     "Token", "TokenType", "TokenExpiresAt", "ProviderReference", "IsDefault",
                     "Status", "FailureReason", "TokenFingerprint", "CreatedAt", "UpdatedAt",
                     "DeletedAt", "IsDeleted")
                SELECT
                    t."Id", t."UserId", 0, t."Provider", NULL, NULL,
                    '', NULL, NULL, t."ProviderReference", FALSE,
                    CASE WHEN t."Status" IN (3, 4) THEN 2 ELSE 1 END,
                    t."FailureReason", NULL, t."CreatedAt", t."UpdatedAt",
                    t."DeletedAt", t."IsDeleted"
                FROM "PaymentMethodTokenizations" t
                WHERE NOT EXISTS (
                    SELECT 1
                    FROM "UserPaymentMethods" m
                    WHERE m."Id" = t."Id"
                       OR (m."Provider" = t."Provider"
                           AND m."ProviderReference" = t."ProviderReference"
                           AND m."IsDeleted" = FALSE)
                );
                """);

            migrationBuilder.DropTable(
                name: "PaymentMethodTokenizations");

            migrationBuilder.Sql(
                """
                WITH ranked_defaults AS (
                    SELECT "Id",
                           ROW_NUMBER() OVER (
                               PARTITION BY "UserId"
                               ORDER BY "CreatedAt" DESC NULLS LAST, "Id") AS row_number
                    FROM "UserPaymentMethods"
                    WHERE "IsDefault" = TRUE AND "IsDeleted" = FALSE AND "Status" = 0
                )
                UPDATE "UserPaymentMethods" m
                SET "IsDefault" = FALSE, "UpdatedAt" = CURRENT_TIMESTAMP
                FROM ranked_defaults ranked
                WHERE m."Id" = ranked."Id" AND ranked.row_number > 1;
                """);

            migrationBuilder.CreateIndex(
                name: "IX_UserPaymentMethods_Provider_ProviderReference",
                table: "UserPaymentMethods",
                columns: new[] { "Provider", "ProviderReference" },
                unique: true,
                filter: "\"ProviderReference\" IS NOT NULL AND \"ProviderReference\" <> '' AND \"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "IX_UserPaymentMethods_UserId_Provider_TokenFingerprint",
                table: "UserPaymentMethods",
                columns: new[] { "UserId", "Provider", "TokenFingerprint" },
                filter: "\"TokenFingerprint\" IS NOT NULL AND \"IsDeleted\" = FALSE");

            migrationBuilder.CreateIndex(
                name: "UX_UserPaymentMethods_OneActiveDefault",
                table: "UserPaymentMethods",
                column: "UserId",
                unique: true,
                filter: "\"IsDefault\" = TRUE AND \"IsDeleted\" = FALSE AND \"Status\" = 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_UserPaymentMethods_OneActiveDefault",
                table: "UserPaymentMethods");

            migrationBuilder.DropIndex(
                name: "IX_UserPaymentMethods_Provider_ProviderReference",
                table: "UserPaymentMethods");

            migrationBuilder.DropIndex(
                name: "IX_UserPaymentMethods_UserId_Provider_TokenFingerprint",
                table: "UserPaymentMethods");

            migrationBuilder.CreateTable(
                name: "PaymentMethodTokenizations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    FailureReason = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false),
                    Provider = table.Column<int>(type: "integer", nullable: false),
                    ProviderReference = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RawResponse = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentMethodTokenizations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentMethodTokenizations_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentMethodTokenizations_Provider_ProviderReference",
                table: "PaymentMethodTokenizations",
                columns: new[] { "Provider", "ProviderReference" });

            migrationBuilder.CreateIndex(
                name: "IX_PaymentMethodTokenizations_UserId",
                table: "PaymentMethodTokenizations",
                column: "UserId");

            migrationBuilder.Sql(
                """
                INSERT INTO "PaymentMethodTokenizations"
                    ("Id", "UserId", "Provider", "ProviderReference", "Status", "RawResponse",
                     "FailureReason", "CreatedAt", "UpdatedAt", "DeletedAt", "IsDeleted")
                SELECT
                    m."Id", m."UserId", m."Provider", COALESCE(m."ProviderReference", ''),
                    CASE WHEN m."Status" = 1 THEN 1 ELSE 3 END,
                    NULL, m."FailureReason", m."CreatedAt", m."UpdatedAt", m."DeletedAt", m."IsDeleted"
                FROM "UserPaymentMethods" m
                WHERE m."Status" <> 0 AND m."Token" = '';

                DELETE FROM "UserPaymentMethods"
                WHERE "Status" <> 0 AND "Token" = '';
                """);

            migrationBuilder.DropColumn(
                name: "FailureReason",
                table: "UserPaymentMethods");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "UserPaymentMethods");

            migrationBuilder.DropColumn(
                name: "TokenFingerprint",
                table: "UserPaymentMethods");
        }
    }
}
