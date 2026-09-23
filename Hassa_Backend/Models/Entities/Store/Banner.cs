using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.Store;

public class Banner : BaseEntity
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
