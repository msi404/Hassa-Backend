namespace Hassa_Backend.Models.Payments;

public class PaymentReconciliationOptions
{
    public int IntervalMinutes { get; set; } = 5;

    /// Skip payments younger than this - the webhook is usually still in flight.
    public int PendingMinAgeMinutes { get; set; } = 2;

    /// Stop polling payments older than this - treat them as abandoned rather than reconciling forever.
    public int PendingMaxAgeHours { get; set; } = 24;
}
