using Hassa_Backend.Models.Entities.Store;

namespace Hassa_Backend.Models.DTOs.Store
{
    public class BrandDTO : BaseDTO
    {
        public string Title { get; set; } = string.Empty;
        public string TitleEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        public ICollection<ProductDTO> Products { get; set; } = new List<ProductDTO>();
    }

    public class BrandSimplifiedDTO
    {
        public string Title { get; set; } = string.Empty;
        public string TitleEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
    }

    public class BrandCreateDTO
    {
        public string Title { get; set; } = string.Empty;
        public string TitleEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
    }

    public class BrandUpdateDTO
    {
        public string Title { get; set; } = string.Empty;
        public string TitleEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
    }
    public class BrandFilterDTO : BaseFilter
    {
        public string? Title { get; set; } 
        public string? TitleEn { get; set; } 
        public string? ImagePath { get; set; } 
    }
}
