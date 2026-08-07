using Hassa_Backend.Models.Enums;

namespace Hassa_Backend.Models.Entities.Store;

public sealed class PromotionContext : BaseEntity
{
    public Guid PromotionId { get; set; }
    public Promotion Promotion { get; set; } = default!;

    public PromotionContextType Context { get; set; }
    public Guid[] ContextIds { get; set; } = [];
    public string[] PhoneNumbers { get; set; } = [];
}
