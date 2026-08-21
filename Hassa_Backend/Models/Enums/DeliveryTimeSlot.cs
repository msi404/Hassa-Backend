using System.Text.Json.Serialization;

namespace Hassa_Backend.Models.Enums;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum DeliveryTimeSlot
{
    Morning = 0,
    Evening = 1
}
