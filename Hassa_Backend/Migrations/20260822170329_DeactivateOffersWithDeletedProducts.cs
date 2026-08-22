using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations
{
    /// <inheritdoc />
    public partial class DeactivateOffersWithDeletedProducts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                """
                UPDATE "Offers" AS offer
                SET "IsActive" = FALSE,
                    "UpdatedAt" = CURRENT_TIMESTAMP
                WHERE offer."IsDeleted" = FALSE
                  AND EXISTS (
                      SELECT 1
                      FROM "OfferItems" AS item
                      INNER JOIN "Products" AS product ON product."Id" = item."ProductId"
                      WHERE item."OfferId" = offer."Id"
                        AND item."IsDeleted" = FALSE
                        AND product."IsDeleted" = TRUE
                  );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // This safety repair is intentionally irreversible because the previous active
            // state cannot be reconstructed reliably after a product has been deleted.
        }
    }
}
