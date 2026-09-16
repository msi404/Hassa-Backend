namespace Hassa_Backend.Exceptions;

public sealed class BeinOtpException(string message, int statusCode) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}
