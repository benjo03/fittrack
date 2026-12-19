using System.Globalization;
using FitTrack.Api.Constants;
using FitTrack.Api.Exceptions;
using FitTrack.Api.Options;
using Microsoft.Extensions.Options;

namespace FitTrack.Api.Services.Files;

public sealed class ImageStorage(IOptions<UploadOptions> options, ILogger<ImageStorage> logger) : IImageStorage
{
    private string Root => Path.GetFullPath(options.Value.Path);

    public async Task<string> SaveAsync(IFormFile file, string folder, CancellationToken cancellationToken)
    {
        if (file.Length == 0)
        {
            throw Invalid(ImageMessages.Empty);
        }

        if (file.Length > options.Value.MaxSizeBytes)
        {
            var megabytes = (double)options.Value.MaxSizeBytes / ImageConstants.BytesPerMegabyte;
            throw Invalid(string.Format(CultureInfo.InvariantCulture, ImageMessages.TooLargeFormat, megabytes.ToString("0.##", CultureInfo.InvariantCulture)));
        }

        var declared = file.ContentType;
        if (ImageSignature.ExtensionFor(declared) is null)
        {
            throw Invalid(ImageMessages.WrongType);
        }

        var header = new byte[ImageConstants.HeaderLength];
        await using (var probe = file.OpenReadStream())
        {
            var read = await probe.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
            if (ImageSignature.Detect(header.AsSpan(0, read)) != declared)
            {
                throw Invalid(ImageMessages.WrongContent);
            }
        }

        var relativePath = $"{folder}/{Guid.NewGuid().ToString(ImageConstants.GuidFileNameFormat)}{ImageSignature.ExtensionFor(declared)}";
        var fullPath = ResolveInsideRoot(relativePath)
            ?? throw new InvalidOperationException("The generated image path is outside the uploads folder.");

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await using var target = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 4096, useAsync: true);
        await using var source = file.OpenReadStream();
        await source.CopyToAsync(target, cancellationToken);

        return relativePath;
    }

    public async Task<StoredImage?> OpenAsync(string relativePath, CancellationToken cancellationToken)
    {
        var fullPath = ResolveInsideRoot(relativePath);
        if (fullPath is null || !File.Exists(fullPath))
        {
            return null;
        }

        var stream = new FileStream(fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 4096, useAsync: true);
        try
        {
            var header = new byte[ImageConstants.HeaderLength];
            var read = await stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
            var contentType = ImageSignature.Detect(header.AsSpan(0, read));
            if (contentType is null)
            {
                await stream.DisposeAsync();
                return null;
            }

            stream.Position = 0;
            return new StoredImage(stream, contentType);
        }
        catch
        {
            await stream.DisposeAsync();
            throw;
        }
    }

    public void DeleteUploaded(string relativePath)
    {
        var fullPath = ResolveInsideRoot(relativePath);
        if (fullPath is null || !Guid.TryParseExact(Path.GetFileNameWithoutExtension(fullPath), ImageConstants.GuidFileNameFormat, out _))
        {
            return;
        }

        try
        {
            File.Delete(fullPath);
        }
        catch (IOException exception)
        {
            // The database no longer points at the file, so a leftover file only wastes space.
            logger.LogWarning(exception, "Could not delete the replaced image {Path}", relativePath);
        }
    }

    // The stored path comes from the database, but it is checked anyway: the resolved path must stay inside the uploads folder.
    private string? ResolveInsideRoot(string relativePath)
    {
        var root = Root;
        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
        var rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar) ? root : root + Path.DirectorySeparatorChar;
        return fullPath.StartsWith(rootWithSeparator, StringComparison.Ordinal) ? fullPath : null;
    }

    private static BusinessException Invalid(string message) =>
        new(message, new Dictionary<string, string[]> { [ImageConstants.FileField] = [message] });
}
