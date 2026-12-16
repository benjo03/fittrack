namespace FitTrack.Api.Exceptions;

public sealed class ForbiddenException(string message) : AppException(message);
