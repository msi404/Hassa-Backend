using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Store
{
    public class PlatformDTO : BaseDTO
    {
        public string Name { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        public string? Color1 { get; set; }
        public string? Color2 { get; set; }
        public string? PlatformApiId { get; set; }

        public Guid? PlatformParantId { get; set; }
        public PlatformSimplifiedDTO? PlatformParant { get; set; }

        public Guid? PlatformTypeId { get; set; }
        public PlatformTypeSimplifiedDTO? PlatformType { get; set; }
        public PlatformCategory ? PlatformCategory { get; set; } 

        public ICollection<ProductDTO> Products { get; set; } = new List<ProductDTO>();
    }

    public class PlatformSimplifiedDTO
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        public string? Color1 { get; set; }
        public string? Color2 { get; set; }
    }

    public class PlatformCreateDTO
    {
        public string Name { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        public string? Color1 { get; set; }
        public string? Color2 { get; set; }
        public string? PlatformApiId { get; set; }
        public Guid? PlatformParantId { get; set; }
        public Guid? PlatformTypeId { get; set; }
        public PlatformCategory ? PlatformCategory { get; set; } 

    }

    public class PlatformUpdateDTO
    {
        public string Name { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        public string? Color1 { get; set; }
        public string? Color2 { get; set; }
        public string? PlatformApiId { get; set; }
        public Guid? PlatformParantId { get; set; }
        public Guid? PlatformTypeId { get; set; }
        public PlatformCategory ? PlatformCategory { get; set; } 

    }

    public class PlatformFilterDTO : BaseFilter
    {
        public string? Name { get; set; }
        public string? NameEn { get; set; }
        public string? PlatformApiId { get; set; }
        public Guid? PlatformParantId { get; set; }
        public Guid? PlatformTypeId { get; set; }
        public PlatformCategory ? PlatformCategory { get; set; } 

    }
}
