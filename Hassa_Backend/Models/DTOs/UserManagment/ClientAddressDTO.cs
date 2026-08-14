namespace Hassa_Backend.Models.DTOs.UserManagment
{
    public class ClientAddressDTO : BaseDTO
    {
        public Guid UserId { get; set; }
        public UserDTO User { get; set; } = default!;
        public string SeconderyPhone { get; set; } = string.Empty;
        public string AdressText { get; set; } = string.Empty;
        public string AddressPoint { get; set; } = string.Empty;
        public TimeOnly ReceiveTime { get; set; }
        public decimal Lat { get; set; }
        public decimal Lng { get; set; }
        public Guid RegionId { get; set; }
        public RegionDTO Region { get; set; } = default!;
    }
    public class ClientAddressCreateDTO
    {
        public Guid UserId { get; set; }
        public string SeconderyPhone { get; set; } = string.Empty;
        public string AdressText { get; set; } = string.Empty;
        public string AddressPoint { get; set; } = string.Empty;
        public TimeOnly ReceiveTime { get; set; }
        public decimal Lat { get; set; }
        public decimal Lng { get; set; }
        public Guid RegionId { get; set; }
    }

    /// <summary>
    /// App-facing request for creating an address for the authenticated user.
    /// The user ID is resolved from the bearer token and must not be supplied by the client.
    /// </summary>
    public sealed class CreateMyAddressRequest
    {
        public string SeconderyPhone { get; set; } = string.Empty;
        public string AdressText { get; set; } = string.Empty;
        public string AddressPoint { get; set; } = string.Empty;
        public TimeOnly ReceiveTime { get; set; }
        public decimal Lat { get; set; }
        public decimal Lng { get; set; }
        public Guid RegionId { get; set; }
    }

    public class ClientAddressUpdateDTO
    {
        public string SeconderyPhone { get; set; } = string.Empty;
        public string AdressText { get; set; } = string.Empty;
        public string AddressPoint { get; set; } = string.Empty;
        public TimeOnly ReceiveTime { get; set; }
        public decimal Lat { get; set; }
        public decimal Lng { get; set; }
        public Guid RegionId { get; set; }
    }

    public class ClientAddressFilterDTO : BaseFilter
    {
        public Guid? UserID { get; set; }
        public string? SeconderyPhone { get; set; } 
        public string? AdressText { get; set; } 
        public string? AddressPoint { get; set; } 
        public TimeOnly? ReceiveTime { get; set; }
        public decimal? Lat { get; set; }
        public decimal? Lng { get; set; }
        public Guid? RegionId { get; set; }
    }
}
