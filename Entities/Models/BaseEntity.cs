using System.ComponentModel.DataAnnotations.Schema;

namespace Hassa_Backend.Entities.Models;

public class BaseEntity
{
    [Column("BaseId")]
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdateAt { get; set; }
    public DateTime DeletedAt { get; set; }
    public bool IsDeleted { get; set; }
}