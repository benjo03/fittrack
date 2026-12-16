namespace FitTrack.Api.Exceptions;

public sealed class NotFoundException(string message) : AppException(message);
