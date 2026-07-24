namespace Hassa_Backend.Models.DTOs.Core
{
    public class AddCartItemDTO
    {
        public Guid ProductId { get; set; }
        public int Quantity { get; set; } = 1;
    }

    public class UpdateCartItemDTO
    {
        public int Quantity { get; set; }
    }
}
