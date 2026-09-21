using System.ComponentModel.DataAnnotations;
using Hassa_Backend.Helpers;
using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Core;

public interface IOrderSelectionFilter
{
    DateOnly? From { get; }
    DateOnly? To { get; }
    OrderStatus? OrderStatus { get; }
    PaymentStatus? PaymentStatus { get; }
    PaymentType? PaymentType { get; }
    DeliveryStatus? DeliveryStatus { get; }
}

/// <summary>All supplied filters intersect; dates refer only to order creation in Asia/Baghdad.</summary>
public sealed class OrderSelectionFilterDTO : IOrderSelectionFilter, IValidatableObject
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public OrderStatus? OrderStatus { get; set; }
    public PaymentStatus? PaymentStatus { get; set; }
    public PaymentType? PaymentType { get; set; }
    public DeliveryStatus? DeliveryStatus { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        => OrderSelection.ValidationErrors(this);
}
