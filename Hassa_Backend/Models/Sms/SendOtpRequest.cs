using System.Text.Json.Serialization;

namespace Hassa_Backend.Models.Sms
{
    public class SendOtpRequest
    {
        [JsonPropertyName("recipient")]
        public string Recipient { get; set; } = "";

        [JsonPropertyName("sender_id")]
        public string SenderId { get; set; } = "";

        [JsonPropertyName("channel")]
        public string Channel { get; set; } = "sms";

        [JsonPropertyName("message")]
        public string Message { get; set; } = "";

        [JsonPropertyName("fallback")]
        public string Fallback { get; set; } = "none";

        [JsonPropertyName("lang")]
        public string Language { get; set; } = "en";
    }
}
