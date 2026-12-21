namespace FitTrack.Api.Constants;

public static class ImageConstants
{
    public const string ExercisesFolder = "exercises";
    public const string NewsFolder = "news";
    public const string ProfilesFolder = "profiles";
    public const string FileField = "file";

    public const string Png = "image/png";
    public const string Jpeg = "image/jpeg";
    public const string Webp = "image/webp";

    public const string PngExtension = ".png";
    public const string JpegExtension = ".jpg";
    public const string WebpExtension = ".webp";

    // Enough bytes to recognise every allowed format: the WebP signature ends at byte 12.
    public const int HeaderLength = 12;

    public const string NoSniffHeaderValue = "nosniff";
    public const int BytesPerMegabyte = 1024 * 1024;

    // The multipart envelope (boundaries, field names) on top of the file itself.
    public const int MultipartOverheadBytes = 64 * 1024;

    public const string GuidFileNameFormat = "N";
    public const string ImageSuffix = "image";
}
