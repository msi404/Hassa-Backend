using Hassa_Backend.Models.DTOs;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Core;

public sealed class DeliveryDTO : BaseDTO
{
    public DeliveryStatus Status { get; set; }
    public string? Provider { get; set; }
    public string? ExternalReference { get; set; }
    public string? Notes { get; set; }
    public DateTime? DispatchedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
}

public sealed class DeliveryCreateDTO
{
    public DeliveryStatus Status { get; set; } = DeliveryStatus.Pending;
    public string? Provider { get; set; }
    public string? ExternalReference { get; set; }
    public string? Notes { get; set; }
    public DateTime? DispatchedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
}

public sealed class DeliveryUpdateDTO
{
    public DeliveryStatus Status { get; set; }
    public string? Provider { get; set; }
    public string? ExternalReference { get; set; }
    public string? Notes { get; set; }
    public DateTime? DispatchedAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
}

public sealed class DeliveryFilterDTO : BaseFilter
{
    public DeliveryStatus? Status { get; set; }
    public string? Provider { get; set; }
    public string? ExternalReference { get; set; }
}
