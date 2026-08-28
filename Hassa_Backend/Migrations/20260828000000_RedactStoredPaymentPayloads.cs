using Hassa_Backend.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hassa_Backend.Migrations;

[DbContext(typeof(AppData))]
[Migration("20260828000000_RedactStoredPaymentPayloads")]
public sealed class RedactStoredPaymentPayloads : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("UPDATE \"Payments\" SET \"GatewayResponse\" = '';");
        migrationBuilder.Sql("UPDATE \"PaymentTransactions\" SET \"ResponsePayload\" = NULL;");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Sensitive provider payloads are intentionally irrecoverable.
    }
}
