using Hassa_Backend.Models.Payments;
using Hassa_Backend.Services.Payments;
using Microsoft.Extensions.Options;

namespace Hassa_Backend.Services.BackgroundJobs;

/// <summary>
/// Belt-and-suspenders reconciliation for payments stuck in Pending: re-checks provider status
/// (Get Payment Status) for payments whose webhook notification may have been missed or delayed,
/// so orders don't stay unconfirmed just because a callback never arrived.
/// </summary>
public sealed class PaymentReconciliationService(
    IServiceScopeFactory scopeFactory,
    IOptions<PaymentReconciliationOptions> options,
    ILogger<PaymentReconciliationService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(Math.Max(1, options.Value.IntervalMinutes));
        using var timer = new PeriodicTimer(interval);

        do
        {
            try
            {
                await ReconcileOnceAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Payment reconciliation run failed.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ReconcileOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var paymentGatewayService = scope.ServiceProvider.GetRequiredService<IPaymentGatewayService>();

        var minAge = TimeSpan.FromMinutes(Math.Max(0, options.Value.PendingMinAgeMinutes));
        var maxAge = TimeSpan.FromHours(Math.Max(1, options.Value.PendingMaxAgeHours));

        var updatedPayments = await paymentGatewayService.ReconcilePendingPaymentsAsync(minAge, maxAge, cancellationToken);
        var updatedMethods = await paymentGatewayService.ReconcilePendingPaymentMethodsAsync(minAge, maxAge, cancellationToken);

        if (updatedPayments > 0 || updatedMethods > 0)
            logger.LogInformation(
                "Payment reconciliation: updated {PaymentCount} payment(s) and {PaymentMethodCount} payment method(s).",
                updatedPayments,
                updatedMethods);
    }
}
