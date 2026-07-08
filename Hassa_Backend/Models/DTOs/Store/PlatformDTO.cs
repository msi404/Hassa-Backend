using Hassa_Backend.Models.Entities.Store;

namespace Hassa_Backend.Models.DTOs.Store
{
    public class PlatformDTO : BaseDTO
    {
        public string Name { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        public ICollection<ProductDTO> Products { get; set; } = new List<ProductDTO>();
    }

    public class PlatformSimplifiedDTO
    {
        
        public string Name { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
    }
    public class PlatformCreateDTO
    {
        public string Name { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
    }
    public class PlatformUpdateDTO
    {
        public string Name { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
    }
    public class PlatformFilterDTO : BaseFilter
    {
        public string? Name { get; set; }
        public string? NameEn { get; set; }
        public string? ImagePath { get; set; }
    } 
}
