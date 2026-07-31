namespace Hassa_Backend.Models.Payments.ZainCash;

public class ZainCashOptions
{
    public string BaseUrl { get; set; } = "";
    public string MerchantId { get; set; } = "";
    public string Secret { get; set; } = "";
    public string Msisdn { get; set; } = "";
    public string Lang { get; set; } = "en";
    public string ServiceType { get; set; } = "Hassa Store";
    public string ReturnUrl { get; set; } = "";
}
