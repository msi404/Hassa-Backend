namespace Hassa_Backend.Models.Enums
{
    public enum ProductType
    {
        Card = 0,
        CardPremium = 1,
        Device = 2,
        DevicePremium = 3,
        Subscription = 4
    }
    public enum DiscountType
    {
        Fixed = 0,
        Percentage = 1
    }

    public enum ProductSource
    {
        Nojoom = 1,
        LikeCard = 2
    }
    public enum Source
    {
        Nojoom = 1,
        LikeCard = 2
    }

    public enum Type
    {
        Key = 1,
        Account = 0
    }
    public enum ProductStatus
    {
        InStock = 0,
        Sold = 1,
        Refunded = 2,
        Cancelled = 3
    }

    public enum PlatformCategory
    {
        Device, 
        Card
    }
}
