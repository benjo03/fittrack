namespace FitTrack.Api.Exceptions;

public sealed class ConflictException(string message, IReadOnlyDictionary<string, string[]>? errors = null)
    : AppException(message, errors);
