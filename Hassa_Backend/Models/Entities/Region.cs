namespace Hassa_Backend.Models.Entities;

public class Region : BaseEntity
{
    public string Name { get; set; }
    public string NameEn { get; set; }
    public string ImagePath { get; set; }
    public string Code { get; set; }
    public Guid ProvinceId { get; set; }
    public Province Province { get; set; }
}