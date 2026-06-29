using Hassa_Backend.Enums;
using Type = Hassa_Backend.Enums.Type;

namespace Hassa_Backend.Entities.Models;

public class Product : BaseEntity
{
    public string Title { get; set; }
    public string TitleEn { get; set; }
    public string Description { get; set; }
    public string DescriptionEn { get; set; }
    public string Instructions { get; set; }
    public string InstructionsEn { get; set; }
    public int ApiProductId { get; set; }
    public bool IsPublished { get; set; }
    public bool OutOfStock { get; set; }
    public int Order { get; set; }
    public ProductSource Source { get; set; }
    public Type Type { get; set; }
    public ProductType ProductType { get; set; }
    public decimal SellingPrice { get; set; }
    public decimal BuyingPrice { get; set; }
    public decimal InstallmentPrice { get; set; }
    public decimal CartLimit { get; set; }
    public bool HasInstallment { get; set; }
    public string ImagePath { get; set; }
    public string ImageList { get; set; }
}