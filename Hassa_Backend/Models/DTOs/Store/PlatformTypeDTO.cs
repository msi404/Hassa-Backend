namespace Hassa_Backend.Models.DTOs.Store;

public sealed class PlatformTypeDTO : BaseDTO
{
    public string Name { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;
    public int OrderIndex { get; set; }
    public ICollection<PlatformSimplifiedDTO> Platforms { get; set; } = new List<PlatformSimplifiedDTO>();
}

public sealed class PlatformTypeSimplifiedDTO
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;
    public int OrderIndex { get; set; }
}

public sealed class PlatformTypeCreateDTO
{
    public string Name { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;
    public int OrderIndex { get; set; }
}

public sealed class PlatformTypeUpdateDTO
{
    public string Name { get; set; } = string.Empty;
    public string NameEn { get; set; } = string.Empty;
    public string ImagePath { get; set; } = string.Empty;
    // Omitted/null preserves the existing display position for older clients.
    public int? OrderIndex { get; set; }
}

public sealed class PlatformTypeFilterDTO : BaseFilter
{
    public string? Name { get; set; }
    public string? NameEn { get; set; }
}
