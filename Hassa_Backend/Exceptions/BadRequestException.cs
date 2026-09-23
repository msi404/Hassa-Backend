namespace Hassa_Backend.Exceptions;

/// <summary>
/// Thrown only at deliberate validation points whose .Message is always curated to be safe to
/// show a client verbatim - distinct from BCL exceptions like ArgumentException or
/// InvalidOperationException, which frameworks and libraries also throw for internal reasons
/// whose message can carry implementation details (M-13). Service code that wants to surface a
/// specific 400 message to the caller should throw this instead of a generic BCL exception type.
/// </summary>
public sealed class BadRequestException(string message) : Exception(message);
