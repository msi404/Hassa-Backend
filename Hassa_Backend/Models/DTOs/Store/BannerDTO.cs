using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.DTOs.Store;

public class BannerDTO : BaseDTO
{
    public string Title { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string DescriptionEn { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;
    public string ImageMobilePath { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public BannerLocation Location { get; set; }
}

public class BannerCreateDTO
{
    public string Title { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string DescriptionEn { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;
    public string ImageMobilePath { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public BannerLocation Location { get; set; }
}

public class BannerUpdateDTO
{
    public string Title { get; set; } = string.Empty;
    public string TitleEn { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string DescriptionEn { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;
    public string ImageMobilePath { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public BannerLocation Location { get; set; }
}

public class BannerFilterDTO : BaseFilter
{
    public string? Title { get; set; }
    public string? TitleEn { get; set; }
    public BannerLocation? Location { get; set; }
}
