namespace Hassa_Backend.DTOs;

public record PricingDto(
    int Id,
    decimal TotalPrice,
    decimal SubTotal
)
{
    public PricingDto() : this(0, TotalPrice: 0, SubTotal: 0) {}
}