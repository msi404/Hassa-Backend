namespace Hassa_Backend.Models.Cards
{
    public class CardsOptions
    {
        public string BaseUrl { get; set; } = "";
        public string Token { get; set; } = "";
        public int RequestTimeoutSeconds { get; set; } = 45;
    }
}
