namespace Hassa_Backend.Models.Payments.Tabadul;

public class TabadulOptions
{
    /// EPG REST root; endpoints hang off it as register.do / getOrderStatus.do.
    public string BaseUrl { get; set; } = "";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";

    /// ISO 4217 numeric currency code sent to the gateway (368 = IQD).
    public string Currency { get; set; } = "";

    /// Where EPG sends the customer after payment. Used when the initiation
    /// request does not carry its own return URL.
    public string ReturnUrl { get; set; } = "";

    /// EPG takes the amount in the currency's minor denomination. How many minor
    /// units make up one IQD is configured gateway-side, so it is set here rather
    /// than hard-coded: 1 sends whole dinars, 1000 sends fils. Confirm with Tabadul
    /// before taking real payments - getting this wrong mis-charges every order.
    public int AmountMultiplier { get; set; } = 1000;
}
