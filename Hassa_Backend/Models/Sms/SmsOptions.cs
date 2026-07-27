namespace Hassa_Backend.Models.Sms
{
    public class SmsOptions
    {
        public string BaseUrl { get; set; } = "";
        public string ApiKey { get; set; } = "";
        public string SenderId { get; set; } = "Hassa";
        public string Channel { get; set; } = "sms";
        public string Fallback { get; set; } = "none";
        public string DefaultLanguage { get; set; } = "en";
    }
}
