namespace Hassa_Backend.Models.Boxy;

public sealed class BoxyOptions
{
    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string ApiSecret { get; set; } = string.Empty;
    public string? SavedPickUpAddressUid { get; set; }
    public bool ReadyToPickUp { get; set; } = true;
    public decimal DeliveryFee { get; set; } = 3_000m;
    public string ShipmentFeeType { get; set; } = "BY_MERCHANT";
    public string PickUpType { get; set; } = "PICK_UP";
    public string DefaultPackageSize { get; set; } = "M";
}

public sealed class BoxyDeliverySyncOptions
{
    public bool? Enabled { get; set; }
    public int IntervalMinutes { get; set; } = 5;
    public int MaxDeliveriesPerRun { get; set; } = 100;
}
