using System.Text.Json.Serialization;

namespace Hassa_Backend.Models.Sms
{
    public class SmsResponse
    {
        [JsonPropertyName("status")]
        public string Status { get; set; } = "";

        [JsonPropertyName("message")]
        public string Message { get; set; } = "";

        [JsonPropertyName("id")]
        public string Id { get; set; } = "";

        [JsonPropertyName("data")]
        public SmsData? Data { get; set; }
    }
    public class SmsData
    {
        [JsonPropertyName("status")]
        public string Status { get; set; } = "";

        [JsonPropertyName("fallback")]
        public string Fallback { get; set; } = "";

        [JsonPropertyName("from")]
        public string From { get; set; } = "";

        [JsonPropertyName("to")]
        public string To { get; set; } = "";

        [JsonPropertyName("message")]
        public string Message { get; set; } = "";

        [JsonPropertyName("sms_type")]
        public string SmsType { get; set; } = "";

        [JsonPropertyName("sms_count")]
        public int SmsCount { get; set; }

        [JsonPropertyName("cost")]
        public decimal Cost { get; set; }

        [JsonPropertyName("send_by")]
        public string SendBy { get; set; } = "";

        [JsonPropertyName("lang")]
        public string Language { get; set; } = "";

        [JsonPropertyName("created_at")]
        public string CreatedAt { get; set; } = "";

        [JsonPropertyName("id")]
        public string Id { get; set; } = "";
    }
}
