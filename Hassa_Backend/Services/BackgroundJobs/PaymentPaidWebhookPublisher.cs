using Hassa_Backend.Models.Payments;
using Hassa_Backend.Services.Payments;
using Microsoft.Extensions.Options;

namespace Hassa_Backend.Services.BackgroundJobs;

public sealed class PaymentPaidWebhookPublisher(
    IServiceScopeFactory scopeFactory,
    IOptions<PaymentPaidWebhookOptions> options,
    ILogger<PaymentPaidWebhookPublisher> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.PollIntervalSeconds));
        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<PaymentPaidWebhookDispatcher>()
                    .DispatchPendingAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Paid webhook delivery pass failed; persisted events will be retried.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
