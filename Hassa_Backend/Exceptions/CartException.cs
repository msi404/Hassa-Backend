namespace Hassa_Backend.Exceptions;

public sealed class CartException(
    string message,
    int statusCode = StatusCodes.Status400BadRequest,
    Exception? innerException = null) : Exception(message, innerException)
{
    public int StatusCode { get; } = statusCode;
}
