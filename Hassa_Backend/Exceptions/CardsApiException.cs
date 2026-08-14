namespace Hassa_Backend.Exceptions;

public sealed class CardsApiException(
    string message,
    int? providerStatusCode = null,
    Exception? innerException = null) : Exception(message, innerException)
{
    public int? ProviderStatusCode { get; } = providerStatusCode;
}
