using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Hassa_Backend.Data;
using Hassa_Backend.Interfaces;
using Hassa_Backend.Models.Payments;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Hassa_Backend.Services.Payments;

public sealed class PaymentPaidWebhookDispatcher(
    AppData context,
    IUnitOfWork unitOfWork,
    HttpClient httpClient,
    IOptions<PaymentPaidWebhookOptions> options,
    ILogger<PaymentPaidWebhookDispatcher> logger)
{
    public async Task DispatchPendingAsync(CancellationToken cancellationToken = default)
    {
        var settings = options.Value;
        if (!settings.Enabled)
            return;

        var now = DateTime.UtcNow;
        var ids = await context.PaymentPaidWebhookEvents.AsNoTracking()
            .Where(e => e.DeliveredAt == null && e.NextAttemptAt <= now)
            .OrderBy(e => e.NextAttemptAt).ThenBy(e => e.Id)
            .Take(settings.BatchSize).Select(e => e.Id)
            .ToListAsync(cancellationToken);

        foreach (var id in ids)
        {
            // The same PostgreSQL lock is shared by workers across application instances.
            // Read after acquiring it so an event delivered by another worker is skipped.
            await unitOfWork.ExecuteWithTransactionLockAsync(id, async ct =>
            {
                var message = await context.PaymentPaidWebhookEvents
                    .SingleOrDefaultAsync(e => e.Id == id, ct);
                if (message is null || message.DeliveredAt is not null || message.NextAttemptAt > DateTime.UtcNow)
                    return false;

                var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
                var signature = Convert.ToHexString(HMACSHA256.HashData(
                    Encoding.UTF8.GetBytes(settings.SigningSecret),
                    Encoding.UTF8.GetBytes($"{timestamp}.{message.Payload}"))).ToLowerInvariant();
                using var request = new HttpRequestMessage(HttpMethod.Post, settings.Url)
                {
                    Content = new StringContent(message.Payload, Encoding.UTF8, "application/json")
                };
                request.Headers.Add("X-Hassa-Event-Id", message.Id.ToString());
                request.Headers.Add("X-Hassa-Timestamp", timestamp);
                request.Headers.Add("X-Hassa-Signature", $"sha256={signature}");

                message.Attempts++;
                message.LastStatusCode = null;
                try
                {
                    using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
                    message.LastStatusCode = (int)response.StatusCode;
                    if (response.IsSuccessStatusCode)
                        message.DeliveredAt = DateTime.UtcNow;
                    else
                        logger.LogWarning("Paid webhook {EventId} returned HTTP {StatusCode}; it will be retried.",
                            id, message.LastStatusCode);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
                {
                    logger.LogWarning(ex, "Paid webhook {EventId} could not be delivered; it will be retried.", id);
                }

                message.UpdatedAt = DateTime.UtcNow;
                message.NextAttemptAt = DateTime.UtcNow.AddSeconds(
                    Math.Min(3600, 5 * Math.Pow(2, Math.Min(message.Attempts - 1, 10))));
                // ExecuteWithTransactionLockAsync persists delivery state before releasing the lock.
                return true;
            }, cancellationToken);
        }
    }
}
