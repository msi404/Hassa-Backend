namespace Hassa_Backend.Models.Payments.QiCard;

public class QiCardOptions
{
    public string BaseUrl { get; set; } = "";
    public string TerminalId { get; set; } = "";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string FinishPaymentUrl { get; set; } = "";
    public string NotificationUrl { get; set; } = "";

    /// RSA public key (PEM) used to verify the "X-Signature" header on incoming webhooks.
    /// Obtained from the QiCard Payment Gateway team - webhook signature checks are skipped
    /// (with a warning logged) while this is blank.
    public string PublicKey { get; set; } = "";
}
