namespace FitTrack.Api.Services.Files;

// The caller owns the stream and must dispose it (the file result does).
public sealed record StoredImage(Stream Content, string ContentType);
