namespace Hassa_Backend.Exceptions;

public sealed class ResourceNotFoundException(string message) : Exception(message);
