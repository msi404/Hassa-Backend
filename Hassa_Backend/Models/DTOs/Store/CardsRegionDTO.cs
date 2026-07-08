using Hassa_Backend.Models.Entities.Store;

namespace Hassa_Backend.Models.DTOs.Store
{
    public class CardsRegionDTO : BaseDTO
    {
        public string Name { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        public ICollection<Product> Products { get; set; } = new List<Product>();
    }

    public class CardsRegionSimplifiedDTO
    {
        public string Name { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
    }

    public class CardRegionCreateDTO
    {
        public string Name { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
    }
    public class CardRegionUpdateDTO
    {
        public string Name { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
    }

    public class CardRegionFilterDTO : BaseFilter
    {
        public string? Name { get; set; }
        public string? NameEn { get; set; }
        public string? ImagePath { get; set; }
    }
}
