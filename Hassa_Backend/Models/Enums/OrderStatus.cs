namespace Hassa_Backend.Models.Enums;

public enum OrderStatus
{
    Pending = 0,
    Processing = 1,
    Confirmed = 2,
    Sent = 3,
    Delivered = 4,
    Cancelled = 5,
    Rejected = 6,
    Refunded = 7,
    Draft = 8
}