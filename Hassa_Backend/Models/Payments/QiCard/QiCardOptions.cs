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

    /// Token kind requested when tokenizing a card: AUTH / NON_RECUR / UNAUTH. Customer-selected
    /// saved-card checkout is non-recurring, so NON_RECUR provides the required payment capability
    /// without granting recurring/off-session capability.
    public string DefaultTokenType { get; set; } = "NON_RECUR";

    /// Enables a server-side saved-token charge without starting a new 3DS challenge. The REST
    /// checkout flow cannot complete a challenge because it has no browser/SDK interaction.
    /// Enable only for terminals where QiCard has approved this token-charge capability.
    public bool AllowUnauthenticatedTokenCharges { get; set; }
}
