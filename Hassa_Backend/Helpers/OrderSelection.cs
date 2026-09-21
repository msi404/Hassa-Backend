using System.ComponentModel.DataAnnotations;
using Hassa_Backend.Models.DTOs.Core;
using Hassa_Backend.Models.Entities.Core;

namespace Hassa_Backend.Helpers;

/// <summary>Shared predicates for the dashboard and paginated order lists. No collection joins.</summary>
public static class OrderSelection
{
    public static readonly TimeZoneInfo Baghdad = TimeZoneInfo.FindSystemTimeZoneById("Asia/Baghdad");

    public static IEnumerable<ValidationResult> ValidationErrors(IOrderSelectionFilter filter)
    {
        if (filter.From > filter.To)
            yield return new("From must be on or before To.", ["From", "To"]);
        // Reserve one day on either side for UTC conversion and the exclusive upper bound.
        if (filter.From == DateOnly.MinValue || filter.To == DateOnly.MinValue
            || filter.From == DateOnly.MaxValue || filter.To == DateOnly.MaxValue)
            yield return new("Dates must be between 0001-01-02 and 9999-12-30.", ["From", "To"]);
        if (filter.OrderStatus.HasValue && !Enum.IsDefined(filter.OrderStatus.Value))
            yield return new("OrderStatus is invalid.", ["OrderStatus"]);
        if (filter.PaymentStatus.HasValue && !Enum.IsDefined(filter.PaymentStatus.Value))
            yield return new("PaymentStatus is invalid.", ["PaymentStatus"]);
        if (filter.PaymentType.HasValue && !Enum.IsDefined(filter.PaymentType.Value))
            yield return new("PaymentType is invalid.", ["PaymentType"]);
        if (filter.DeliveryStatus.HasValue && !Enum.IsDefined(filter.DeliveryStatus.Value))
            yield return new("DeliveryStatus is invalid.", ["DeliveryStatus"]);
    }

    public static DateTime StartUtc(DateOnly day)
        => TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), Baghdad);

    public static IQueryable<Order> Apply(IQueryable<Order> query, IOrderSelectionFilter filter)
    {
        var errors = ValidationErrors(filter).ToList();
        if (errors.Count != 0)
            throw new ArgumentException(string.Join(" ", errors.Select(x => x.ErrorMessage)));

        query = query.Where(o => !o.IsDeleted);
        if (filter.From is { } from)
        {
            var start = StartUtc(from);
            query = query.Where(o => o.CreatedAt >= start);
        }
        if (filter.To is { } to)
        {
            var end = StartUtc(to.AddDays(1));
            query = query.Where(o => o.CreatedAt < end);
        }
        if (filter.OrderStatus is { } orderStatus)
            query = query.Where(o => o.Status == orderStatus);
        if (filter.PaymentStatus is { } paymentStatus)
            query = query.Where(o => o.PaymentStatus == paymentStatus);
        if (filter.PaymentType is { } paymentType)
            query = query.Where(o => o.Payment != null && !o.Payment.IsDeleted && o.Payment.PaymentType == paymentType);
        if (filter.DeliveryStatus is { } deliveryStatus)
            query = query.Where(o => o.Delivery != null && !o.Delivery.IsDeleted && o.Delivery.Status == deliveryStatus);
        return query;
    }
}
