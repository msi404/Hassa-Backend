namespace Hassa_Backend.DataTransferObjects;

public record ProductDto(
    int Id,
    string Title,
    string TitleEn,
    string Description,
    string DescriptionEn,
    string Instructions,
    string InstructionsEn)
{
    public ProductDto() : this(0, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty, string.Empty) 
    {
    }
}