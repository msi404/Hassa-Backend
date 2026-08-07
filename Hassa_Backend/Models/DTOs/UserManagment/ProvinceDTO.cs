namespace Hassa_Backend.Models.DTOs.UserManagment
{
    public class ProvinceDTO : BaseDTO
    {
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
        public ICollection<RegionDTO> Regions { get; set; } = new List<RegionDTO>();
    }
    public class ProvinceCreateDTO
    {
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
    }

    public class ProvinceUpdateDTO
    {
        public string Name { get; set; } = string.Empty;
        public string Code { get; set; } = string.Empty;
    }

    public class ProvinceFilterDTO : BaseFilter
    {
        public string? Name { get; set; }
    }
}
