namespace Hassa_Backend.Models.LikeCard;

public class LikeCardOptions
{
    public string BaseUrl { get; set; } = "https://taxes.like4app.com/online/";
    public string DeviceId { get; set; } = "";
    public string Email { get; set; } = "";
    public string PhoneNumber { get; set; } = "";
    public string HashKey { get; set; } = "";
    public string SecretKey { get; set; } = "";
    public string SecretIV { get; set; } = "";
    public string SecurityCode { get; set; } = "";
    public int LangId { get; set; } = 1;
    public int RequestTimeoutSeconds { get; set; } = 45;
    public int MaxConcurrentCatalogRequests { get; set; } = 2;
    public int TransientRetryCount { get; set; } = 1;
    public int TransientRetryDelayMilliseconds { get; set; } = 750;
}
