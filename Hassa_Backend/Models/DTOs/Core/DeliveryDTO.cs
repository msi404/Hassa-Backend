namespace Hassa_Backend.Models.DTOs.Core
{
    public class DeliveryDTO : BaseDTO
    {
        public string HoldId { get; set; } = string.Empty;
        public DateTime HoldCreatedAt { get; set; }
        public string DeliveryError { get; set; } = string.Empty;
    }

    public class DeliveryCreateDTO
    {
        public string HoldId { get; set; } = string.Empty;
        public DateTime HoldCreatedAt { get; set; }
        public string DeliveryError { get; set; } = string.Empty;
    }

    public class DeliveryUpdateDTO
    {
        public string HoldId { get; set; } = string.Empty;
        public DateTime HoldCreatedAt { get; set; }
        public string DeliveryError { get; set; } = string.Empty;
    }

    public class DeliveryFilterDTO : BaseFilter
    {
        public string? HoldId { get; set; }
        public string? DeliveryError { get; set; }
    }
}
