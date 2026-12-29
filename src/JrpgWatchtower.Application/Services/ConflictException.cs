namespace JrpgWatchtower.Application.Services;

public sealed class ConflictException(string message, Exception? innerException = null)
    : Exception(message, innerException);
