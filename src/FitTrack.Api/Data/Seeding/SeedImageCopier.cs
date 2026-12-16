namespace FitTrack.Api.Data.Seeding;

public static class SeedImageCopier
{
    // Copies seed images that are missing or changed. Uploaded files have other names and are not touched.
    public static async Task CopyAsync(string sourceRoot, string targetRoot, CancellationToken cancellationToken)
    {
        foreach (var source in Directory.EnumerateFiles(sourceRoot, "*.png", SearchOption.AllDirectories))
        {
            var target = Path.Combine(targetRoot, Path.GetRelativePath(sourceRoot, source));
            var content = await File.ReadAllBytesAsync(source, cancellationToken);

            var current = File.Exists(target) ? await File.ReadAllBytesAsync(target, cancellationToken) : null;
            if (current is not null && content.SequenceEqual(current))
            {
                continue;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            await File.WriteAllBytesAsync(target, content, cancellationToken);
        }
    }
}
