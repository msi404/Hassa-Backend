namespace Hassa_Backend.Models.Payments;

public sealed class PaymentPaidWebhookOptions
{
    public const string SectionName = "PaymentPaidWebhook";
    public bool Enabled { get; set; }
    public string Url { get; set; } = string.Empty;
    public string SigningSecret { get; set; } = string.Empty;
    public int PollIntervalSeconds { get; set; } = 5;
    public int TimeoutSeconds { get; set; } = 10;
    public int BatchSize { get; set; } = 25;
}
