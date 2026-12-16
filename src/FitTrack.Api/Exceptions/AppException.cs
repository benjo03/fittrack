namespace FitTrack.Api.Exceptions;

// Base class for every expected failure. The exception middleware maps each subclass to an HTTP status.
public abstract class AppException : Exception
{
    protected AppException(string message, IReadOnlyDictionary<string, string[]>? errors = null)
        : base(message)
    {
        Errors = errors;
    }

    // Optional field name -> messages, returned in the standard validation problem format.
    public IReadOnlyDictionary<string, string[]>? Errors { get; }
}
