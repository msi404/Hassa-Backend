namespace Hassa_Backend.Models.Payments.ZainCash;

public class ZainCashOptions
{
    public string BaseUrl { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public string CallbackSigningKey { get; set; } = "";
    public string ApiKey { get; set; } = "";
    public string Scope { get; set; } = "payment:read payment:write";
    public string Lang { get; set; } = "en";
    public string ServiceType { get; set; } = "Hassa Store";
    public string ReturnUrl { get; set; } = "";
    public string SuccessUrl { get; set; } = "";
    public string FailureUrl { get; set; } = "";
}
