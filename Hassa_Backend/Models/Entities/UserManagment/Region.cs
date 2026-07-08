namespace Hassa_Backend.Models.Entities.UserManagment;

public class Region : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty ;
    public string ImagePath { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public Guid ProvinceId { get; set; }
    public Province Province { get; set; } = default!;
}