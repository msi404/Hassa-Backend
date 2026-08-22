namespace Hassa_Backend.Models.DTOs.Store
{
    public class OfferItemCreateDTO
    {
        public Guid ProductId { get; set; }
        public int DisplayOrder { get; set; }
    }

    public class CreateOfferRequest
    {
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? ImagePath { get; set; }
        public decimal DiscountPrice { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public List<OfferItemCreateDTO> Items { get; set; } = new();
    }

    public class UpdateOfferRequest
    {
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? ImagePath { get; set; }
        public decimal DiscountPrice { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public List<OfferItemCreateDTO> Items { get; set; } = new();
    }

    public class OfferItemResponse
    {
        public Guid ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? ProductImage { get; set; }
        public decimal Price { get; set; }
        public int DisplayOrder { get; set; }
        public bool IsAvailable { get; set; }
        public string? UnavailableReason { get; set; }
    }

    public class OfferResponse
    {
        public Guid Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? ImagePath { get; set; }
        public bool IsActive { get; set; }
        public string? UnavailableReason { get; set; }

        public decimal OriginalPrice { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal FinalPrice { get; set; }

        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }

        public List<OfferItemResponse> Items { get; set; } = new();
    }

    public class OfferSummaryResponse
    {
        public Guid Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? ImagePath { get; set; }
        public bool IsActive { get; set; }
        public string? UnavailableReason { get; set; }

        public decimal OriginalPrice { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal FinalPrice { get; set; }

        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }

        public int ItemCount { get; set; }

        public List<OfferItemResponse> Items { get; set; } = new();
    }

    public class OfferFilterDTO : BaseFilter
    {
        public bool? IsActive { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
    }
}
