using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Hassa_Backend.Models.DTOs.Common;

public sealed class SearchFilterDTO
{
    [Required]
    [StringLength(100, MinimumLength = 1)]
    [RegularExpression(@"^.*\S.*$", ErrorMessage = "Query must contain at least one non-whitespace character.")]
    public string Query { get; set; } = string.Empty;

    [Range(1, int.MaxValue)]
    public int PageNumber { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
}

public sealed class SearchResultDTO
{
    public string EntityType { get; set; } = string.Empty;
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Subtitle { get; set; }
    public string? ImagePath { get; set; }
    public DateTime? CreatedAt { get; set; }

    [JsonIgnore]
    public int Score { get; set; }
}
