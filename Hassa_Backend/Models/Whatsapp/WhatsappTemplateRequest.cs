using System.Text.Json.Serialization;

namespace Hassa_Backend.Models.Whatsapp
{
    public class SendTemplateRequest
    {
        [JsonPropertyName("messaging_product")]
        public string MessagingProduct { get; set; } = "whatsapp";

        [JsonPropertyName("recipient_type")]
        public string RecipientType { get; set; } = "individual";

        [JsonPropertyName("to")]
        public string To { get; set; } = "";

        [JsonPropertyName("type")]
        public string Type { get; set; } = "template";

        [JsonPropertyName("template")]
        public Template Template { get; set; } = new();
    }

    public class Template
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("language")]
        public Language Language { get; set; } = new();

        [JsonPropertyName("components")]
        public List<Component> Components { get; set; } = [];
    }

    public class Language
    {
        [JsonPropertyName("code")]
        public string Code { get; set; } = "ar";
    }

    public class Component
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = "";

        [JsonPropertyName("sub_type")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? SubType { get; set; }

        [JsonPropertyName("index")]
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? Index { get; set; }

        [JsonPropertyName("parameters")]
        public List<Parameter> Parameters { get; set; } = [];
    }

    public class Parameter
    {
        [JsonPropertyName("type")]
        public string Type { get; set; } = "text";

        [JsonPropertyName("text")]
        public string Text { get; set; } = "";
    }
}
