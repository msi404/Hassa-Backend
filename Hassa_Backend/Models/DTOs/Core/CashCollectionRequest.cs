using System.ComponentModel.DataAnnotations;

namespace Hassa_Backend.Models.DTOs.Core;

public sealed class CashCollectionRequest
{
    [Range(typeof(decimal), "1", "9223372036854775807")]
    public decimal Amount { get; set; }

    [Required, MaxLength(200)]
    public string ReceiptReference { get; set; } = string.Empty;
}
