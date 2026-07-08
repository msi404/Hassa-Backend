using Hassa_Backend.Models.Entities.UserManagment;

namespace Hassa_Backend.Models.DTOs.UserManagment
{
    public class RegionDTO : BaseDTO
    {
        public string Name { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public Guid ProvinceId { get; set; }
        public ProvinceDTO Province { get; set; } = default!;
    }

    public class RegionCreateDTO
    {
        public string Name { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public Guid ProvinceId { get; set; }
    }

    public class RegionUpdateDTO
    {
        public string Name { get; set; } = string.Empty;
        public string NameEn { get; set; } = string.Empty;
        public string ImagePath { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public Guid ProvinceId { get; set; }
    }

    public class RegionFilterDTO : BaseFilter
    {
        public string? Name { get; set; }
        public string? NameEn { get; set; }
        public string? ImagePath { get; set; }
        public string? Code { get; set; }
        public Guid? ProvinceId { get; set; }
    }
}
