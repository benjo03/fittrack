namespace FitTrack.Api.Services.Files;

public interface IImageStorage
{
    // Validates size, declared type and magic bytes, then stores the file under a new random name.
    // Returns the path relative to the uploads folder.
    Task<string> SaveAsync(IFormFile file, string folder, CancellationToken cancellationToken);

    // Null when the path leaves the uploads folder, the file is missing or it is not an allowed image.
    Task<StoredImage?> OpenAsync(string relativePath, CancellationToken cancellationToken);

    // Removes a file this storage created. Seed images and anything outside the uploads folder are left alone.
    void DeleteUploaded(string relativePath);
}
