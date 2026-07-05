using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities;

public class Card : BaseEntity
{
    public string Title { get; set; }
    public string TitleEn { get; set; }
    public Guid PricingId { get; set; }
    public Pricing Pricing { get; set; }
    public ProductStatus Status { get; set; }
    public string ImagePath { get; set; }
} 