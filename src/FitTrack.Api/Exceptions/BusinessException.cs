namespace FitTrack.Api.Exceptions;

public sealed class BusinessException(string message, IReadOnlyDictionary<string, string[]>? errors = null)
    : AppException(message, errors);
