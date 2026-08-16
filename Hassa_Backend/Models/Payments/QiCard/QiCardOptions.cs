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

    /// Token kind requested when tokenizing a card: AUTH / NON_RECUR / UNAUTH. The doc doesn't
    /// define these - UNAUTH is a best guess for "chargeable later without cardholder
    /// re-authentication" (a real saved-card/one-tap experience). Confirm with QiCard once
    /// ChargeTokenAsync can be tested end-to-end in sandbox; change here if UNAUTH still 3DS-challenges.
    public string DefaultTokenType { get; set; } = "UNAUTH";
}
