namespace Hassa_Backend.Models.DTOs.Dashboard;

public sealed record DashboardOrderSerialDTO(
    Guid CardId,
    Guid OrderItemId,
    Guid ProductId,
    string ProductName,
    int UnitIndex,
    string? SerialCode,
    string? ValidTo,
    string? ErrorCode);

public sealed record DashboardOrderSerialsDTO(Guid OrderId, IReadOnlyList<DashboardOrderSerialDTO> Serials);
