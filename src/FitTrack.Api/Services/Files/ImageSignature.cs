using FitTrack.Api.Constants;

namespace FitTrack.Api.Services.Files;

// Recognises the allowed image formats by their first bytes, so a renamed file is not taken for an image.
public static class ImageSignature
{
    private static readonly byte[] PngHeader = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly byte[] JpegHeader = [0xFF, 0xD8, 0xFF];
    private static readonly byte[] RiffHeader = "RIFF"u8.ToArray();
    private static readonly byte[] WebpMarker = "WEBP"u8.ToArray();
    private const int WebpMarkerOffset = 8;

    // Returns the content type, or null when the bytes are none of the allowed formats.
    public static string? Detect(ReadOnlySpan<byte> header)
    {
        if (header.StartsWith(PngHeader))
        {
            return ImageConstants.Png;
        }

        if (header.StartsWith(JpegHeader))
        {
            return ImageConstants.Jpeg;
        }

        if (header.StartsWith(RiffHeader)
            && header.Length >= WebpMarkerOffset + WebpMarker.Length
            && header.Slice(WebpMarkerOffset, WebpMarker.Length).SequenceEqual(WebpMarker))
        {
            return ImageConstants.Webp;
        }

        return null;
    }

    public static string? ExtensionFor(string contentType) => contentType switch
    {
        ImageConstants.Png => ImageConstants.PngExtension,
        ImageConstants.Jpeg => ImageConstants.JpegExtension,
        ImageConstants.Webp => ImageConstants.WebpExtension,
        _ => null,
    };
}
