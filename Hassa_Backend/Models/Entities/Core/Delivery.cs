using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.Core
{
    public class Delivery : BaseEntity
    {
        public DeliveryStatus Status { get; set; } = DeliveryStatus.Pending;
        public string? Provider { get; set; }
        public string? ExternalReference { get; set; }
        public string? Notes { get; set; }
        public DateTime? DispatchedAt { get; set; }
        public DateTime? DeliveredAt { get; set; }
    }
}
